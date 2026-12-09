using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Rerum.Application.Respaldos;
using Rerum.Application.Seguridad;
using Rerum.Contracts.Respaldos;
using Rerum.Contracts.Usuarios;
using Rerum.Infrastructure.Respaldos;
using Rerum.Server.Configuration;

namespace Rerum.IntegrationTests;

public sealed class RespaldoZipHttpsTests(BaseDatosFixture fixture) : IClassFixture<BaseDatosFixture>
{
    private const string Usuario = "presidente.zip.f4";
    private const string Imagen = "imagenes/f4.png";
    private const string Documento = "documentos/f4.pdf";
    private const string CredencialAjena = "marcador-sintetico-que-no-debe-empacarse";

    [RestauracionTemporalFact]
    public async Task CapturaVerificaYRestauraUnZipPorHttps()
    {
        DirectoryInfo raiz = Directory.CreateTempSubdirectory("rerum-f4-zip-");
        try
        {
            using var plazo = new CancellationTokenSource(TimeSpan.FromMinutes(90));
            CancellationToken ct = plazo.Token;
            string password = $"Sintetica-{Guid.NewGuid():N}!";
            await SembrarAsync(password, ct);
            byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGMQaHD4DwADRAHQMo9CfwAAAABJRU5ErkJggg==");
            byte[] pdf = CrearPdf();
            await EscribirAsync(raiz.FullName, Imagen, png, ct);
            await EscribirAsync(raiz.FullName, Documento, pdf, ct);
            await EscribirAsync(raiz.FullName, "documentos/sin-referencia.pdf", pdf, ct);
            var hashes = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [Imagen] = Convert.ToHexString(SHA256.HashData(png)),
                [Documento] = Convert.ToHexString(SHA256.HashData(pdf))
            };

            var origen = new NpgsqlConnectionStringBuilder(fixture.CadenaConexionPrueba);
            Assert.Equal("127.0.0.1", origen.Host);
            Assert.Equal(5433, origen.Port);
            Assert.Equal("rerum_test_operador", origen.Username);
            Assert.StartsWith("rerum_test_", origen.Database!, StringComparison.Ordinal);
            string control = Environment.GetEnvironmentVariable("RERUM_TEST_CONNECTION")!;
            Instantanea evidencia;
            await using (var conexion = new NpgsqlConnection(origen.ConnectionString))
            {
                await conexion.OpenAsync(ct);
                evidencia = await LeerInstantaneaAsync(conexion, ct);
            }

            var observacion = new Observacion(evidencia, hashes, raiz.FullName);
            using var https = new ServidorHttpsPruebas();
            string respaldos = Path.Combine(raiz.FullName, "respaldos");
            await using WebApplication app = Program.CrearAplicacion([], builder =>
            {
                https.Configurar(builder);
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Rerum"] = origen.ConnectionString,
                    ["ConnectionStrings:RerumMantenimiento"] = control,
                    ["Archivos:Imagenes"] = Path.Combine(raiz.FullName, "imagenes"),
                    ["Archivos:Documentos"] = Path.Combine(raiz.FullName, "documentos"),
                    ["Respaldos:Carpeta"] = respaldos,
                    ["Respaldos:RaicesLocalesExclusivas"] = "true",
                    ["Respaldos:HabilitarEnsayoAislado"] = "true",
                    ["Respaldos:IdentidadControlRestauracion"] = Environment.GetEnvironmentVariable("RERUM_TEST_IDENTIDAD_CONTROL"),
                    ["Respaldos:RutaPgDump"] = RutaHerramienta("pg_dump"),
                    ["Respaldos:RutaPgRestore"] = RutaHerramienta("pg_restore"),
                    ["PruebaF4:CredencialAjena"] = CredencialAjena
                });
                builder.Host.ConfigureContainer<IServiceCollection>((_, servicios) =>
                {
                    servicios.RemoveAll<ICapturaIntegral>();
                    servicios.AddScoped<CapturaIntegral>();
                    servicios.AddScoped<ICapturaIntegral>(proveedor =>
                        new CapturaObservada(proveedor.GetRequiredService<CapturaIntegral>(), observacion));
                });
            });
            await app.StartAsync(ct);
            using var cliente = https.CrearCliente(app);
            cliente.Timeout = TimeSpan.FromMinutes(50);
            Assert.Equal(Uri.UriSchemeHttps, cliente.BaseAddress!.Scheme);
            using var login = await cliente.PostAsJsonAsync("/auth/login", new LoginRequest { Usuario = Usuario, Password = password }, ct);
            login.EnsureSuccessStatusCode();
            var sesion = await login.Content.ReadFromJsonAsync<LoginResponse>(ct);
            Assert.False(string.IsNullOrWhiteSpace(sesion?.Token));
            cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sesion!.Token);

            using var captura = await cliente.PostAsync("/respaldos/integral", null, ct);
            Assert.Equal(HttpStatusCode.Created, captura.StatusCode);
            var respaldo = await captura.Content.ReadFromJsonAsync<RespaldoDto>(ct);
            Assert.NotNull(respaldo);
            Assert.EndsWith(".zip", respaldo.NombreArchivo, StringComparison.Ordinal);
            string paquete = Assert.Single(Directory.EnumerateFiles(respaldos, "*.zip"));
            Assert.Equal(respaldo.NombreArchivo, Path.GetFileName(paquete));
            await ComprobarPaqueteAsync(paquete, hashes, origen.Password, password, ct);

            using var verificacion = await cliente.PostAsync($"/respaldos/{respaldo.Id}/verificar", null, ct);
            verificacion.EnsureSuccessStatusCode();
            Assert.True((await verificacion.Content.ReadFromJsonAsync<VerificacionRespaldoDto>(ct))?.Valido);
            using var vigente = await cliente.PostAsync($"/respaldos/{respaldo.Id}/restaurar", null, ct);
            Assert.Equal(HttpStatusCode.Forbidden, vigente.StatusCode);

            using var ensayo = await cliente.PostAsJsonAsync($"/respaldos/{respaldo.Id}/restaurar-prueba",
                new RestaurarRespaldoRequest { Confirmacion = password }, ct);
            if (!ensayo.IsSuccessStatusCode)
            {
                string respuesta = await ensayo.Content.ReadAsStringAsync(ct);
                Assert.Fail($"El endpoint de ensayo devolvió {ensayo.StatusCode}: {respuesta}");
            }

            var restaurado = await ensayo.Content.ReadFromJsonAsync<ResultadoRestauracionPrueba>(ct);
            Assert.NotNull(restaurado);
            Assert.True(restaurado.Exitoso, restaurado.Mensaje);
            Assert.Equal(observacion.BaseRecuperada, restaurado.BaseDatos);
            Assert.StartsWith("rerum_restore_test_", restaurado.BaseDatos, StringComparison.Ordinal);
            Assert.Empty(Directory.EnumerateDirectories(respaldos, ".trabajo-*"));
            await using var controlPg = new NpgsqlConnection(control);
            await controlPg.OpenAsync(ct);
            await using var consulta = new NpgsqlCommand("SELECT NOT EXISTS (SELECT FROM pg_database WHERE datname = @base)", controlPg);
            consulta.Parameters.AddWithValue("base", restaurado.BaseDatos);
            Assert.True(await consulta.ExecuteScalarAsync(ct) is true, "La base temporal del ensayo debe haberse eliminado.");
            await app.StopAsync(ct);
        }
        finally
        {
            raiz.Delete(recursive: true);
        }
    }

    private async Task SembrarAsync(string password, CancellationToken ct)
    {
        await using var semilla = fixture.CrearContextoSemillas();
        await semilla.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO administracion (cedula, nombres_admin, telefono_admin, cargo, rol_db, username, password_hash,
                debe_cambiar_password, es_presidente)
            VALUES ('F4ZIP001', 'Presidencia sintética', '000', 'Presidencia', 'r_admin', {Usuario},
                {new ServicioPassword().Generar(password)}, false, true);

            WITH categoria AS (
                INSERT INTO categoria_area (nombre_area, codigo_prefijo)
                VALUES ('Categoría sintética F4 ZIP', 'F4ZIP') RETURNING id_categoria
            ), area AS (
                INSERT INTO area_trabajo (area_trab_nombre)
                VALUES ('Área sintética F4 ZIP') RETURNING id_area_trab
            ), trabajador AS (
                INSERT INTO trabajadores (id_area_trab, identificacion, trab_nombres, contacto)
                SELECT id_area_trab, 'F4ZIP001', 'Trabajador sintético', '000' FROM area RETURNING id_trabajador
            ), producto AS (
                INSERT INTO producto (codigo_barras, id_categoria, prod_nombre, tipo, cantidad_actual, imagen)
                SELECT 'F4ZIP-001', id_categoria, 'Consumible sintético', true, 7, 'f4.png' FROM categoria RETURNING codigo_barras
            ), movimiento AS (
                INSERT INTO movimiento (id_admin, id_trabajador, mov_cantidad, id_autoriza, estado_aprobacion)
                SELECT a.id_admin, t.id_trabajador, 2, a.id_admin, 'APROBADA' FROM trabajador t
                CROSS JOIN administracion a WHERE a.username = {Usuario} RETURNING id_movimiento, id_admin
            ), detalle AS (
                INSERT INTO sal_d_prod (id_movimiento, codigo_barras, cantidad)
                SELECT m.id_movimiento, p.codigo_barras, 2 FROM movimiento m CROSS JOIN producto p
            )
            INSERT INTO documento (id_movimiento, nombre_archivo, ruta, id_admin)
            SELECT id_movimiento, 'f4.pdf', 'f4.pdf', id_admin FROM movimiento;
            """, ct);
    }

    private static async Task ComprobarPaqueteAsync(string paquete, Dictionary<string, string> hashes,
        string? passwordPostgres, string passwordAplicacion, CancellationToken ct)
    {
        await using var flujo = File.OpenRead(paquete);
        ManifiestoRespaldo manifiesto = await PaqueteRespaldo.VerificarAsync(flujo, ct);
        Assert.StartsWith("17.", manifiesto.VersionPostgreSql, StringComparison.Ordinal);
        Assert.Equal(1, manifiesto.Formato);
        Assert.Equal(4, manifiesto.Archivos.Count);
        foreach ((string ruta, string hash) in hashes)
        {
            Assert.Equal(hash, Assert.Single(manifiesto.Archivos, archivo => archivo.Ruta == ruta).Sha256);
        }

        flujo.Position = 0;
        using var zip = new ZipArchive(flujo, ZipArchiveMode.Read);
        await using var dump = zip.GetEntry(PaqueteRespaldo.Volcado)!.Open();
        byte[] firma = new byte[5];
        await dump.ReadExactlyAsync(firma, ct);
        Assert.Equal("PGDMP", Encoding.ASCII.GetString(firma));
        await using var configuracion = zip.GetEntry(PaqueteRespaldo.Configuracion)!.Open();
        using var lector = new StreamReader(configuracion);
        string contenido = await lector.ReadToEndAsync(ct);
        using var json = JsonDocument.Parse(contenido);
        Assert.Equal("America/Guayaquil", json.RootElement.GetProperty("zonaHoraria").GetString());
        Assert.DoesNotContain("ConnectionStrings", contenido, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Password", contenido, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(CredencialAjena, contenido, StringComparison.Ordinal);
        Assert.False(contenido.Contains(passwordAplicacion, StringComparison.Ordinal),
            "La configuración incluye la credencial sintética de la aplicación.");
        if (!string.IsNullOrEmpty(passwordPostgres))
        {
            Assert.False(contenido.Contains(passwordPostgres, StringComparison.Ordinal),
                "La configuración incluye la credencial PostgreSQL.");
        }
    }

    private static async Task<Instantanea> LeerInstantaneaAsync(NpgsqlConnection conexion, CancellationToken ct)
    {
        await using var consulta = new NpgsqlCommand("""
            SELECT p.cantidad_actual, p.imagen, s.cantidad, d.ruta, a.username, t.identificacion,
                   a.id_admin, t.id_trabajador, m.id_movimiento, d.id_documento,
                   (SELECT last_value FROM administracion_id_admin_seq),
                   (SELECT last_value FROM trabajadores_id_trabajador_seq),
                   (SELECT last_value FROM movimiento_id_movimiento_seq),
                   (SELECT last_value FROM documento_id_documento_seq),
                   (SELECT is_called AND last_value >= (SELECT max(id_admin) FROM administracion)
                      FROM administracion_id_admin_seq)
                   AND (SELECT is_called AND last_value >= (SELECT max(id_trabajador) FROM trabajadores)
                      FROM trabajadores_id_trabajador_seq)
                   AND (SELECT is_called AND last_value >= (SELECT max(id_movimiento) FROM movimiento)
                      FROM movimiento_id_movimiento_seq)
                   AND (SELECT is_called AND last_value >= (SELECT max(id_documento) FROM documento)
                      FROM documento_id_documento_seq)
            FROM producto p JOIN sal_d_prod s USING (codigo_barras)
            JOIN movimiento m USING (id_movimiento) JOIN documento d USING (id_movimiento)
            JOIN administracion a ON a.id_admin = m.id_admin JOIN trabajadores t ON t.id_trabajador = m.id_trabajador
            WHERE p.codigo_barras = 'F4ZIP-001'
            """, conexion);
        await using NpgsqlDataReader fila = await consulta.ExecuteReaderAsync(ct);
        Assert.True(await fila.ReadAsync(ct));
        Assert.True(fila.GetBoolean(14), "Las secuencias restauradas deben alcanzar el máximo de las tablas.");
        var datos = new Instantanea(fila.GetDecimal(0), fila.GetString(1), fila.GetDecimal(2), fila.GetString(3),
            fila.GetString(4), fila.GetString(5), fila.GetInt32(6), fila.GetInt32(7), fila.GetInt32(8), fila.GetInt32(9),
            fila.GetInt64(10), fila.GetInt64(11), fila.GetInt64(12), fila.GetInt64(13));
        Assert.False(await fila.ReadAsync(ct));
        return datos;
    }

    private static async Task EscribirAsync(string raiz, string relativa, byte[] datos, CancellationToken ct)
    {
        string ruta = Path.Combine(raiz, relativa);
        Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
        await File.WriteAllBytesAsync(ruta, datos, ct);
    }

    private static byte[] CrearPdf()
    {
        string[] objetos =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 72 72] >>"
        ];
        var pdf = new StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        foreach (string objeto in objetos)
        {
            offsets.Add(pdf.Length);
            pdf.Append(System.Globalization.CultureInfo.InvariantCulture, $"{offsets.Count} 0 obj\n{objeto}\nendobj\n");
        }

        int xref = pdf.Length;
        pdf.Append("xref\n0 4\n0000000000 65535 f \n");
        foreach (int offset in offsets)
        {
            pdf.Append(System.Globalization.CultureInfo.InvariantCulture, $"{offset:D10} 00000 n \n");
        }

        pdf.Append(System.Globalization.CultureInfo.InvariantCulture, $"trailer\n<< /Root 1 0 R /Size 4 >>\nstartxref\n{xref}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(pdf.ToString());
    }

    private static string RutaHerramienta(string nombre)
    {
        string ejecutable = OperatingSystem.IsWindows() ? $"{nombre}.exe" : nombre;
        string instalada = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "PostgreSQL", "17", "bin", ejecutable);
        return File.Exists(instalada) ? instalada : ejecutable;
    }

    private sealed record Instantanea(decimal Stock, string Imagen, decimal Salida, string Documento, string Usuario,
        string Trabajador, int IdAdmin, int IdTrabajador, int IdMovimiento, int IdDocumento,
        long SecuenciaAdmin, long SecuenciaTrabajador, long SecuenciaMovimiento, long SecuenciaDocumento);

    private sealed class Observacion(Instantanea origen, Dictionary<string, string> hashes, string raiz)
    {
        public string? BaseRecuperada { get; private set; }

        public async Task ComprobarAsync(NpgsqlConnection conexion, IReadOnlyDictionary<string, string> archivos, CancellationToken ct)
        {
            Assert.Equal(origen, await LeerInstantaneaAsync(conexion, ct));
            Assert.Equal(hashes.Count, archivos.Count);
            foreach ((string ruta, string hash) in hashes)
            {
                string recuperado = archivos[ruta];
                Assert.NotEqual(Path.Combine(raiz, ruta.Replace('/', Path.DirectorySeparatorChar)), recuperado);
                await using var flujo = File.OpenRead(recuperado);
                Assert.Equal(hash, Convert.ToHexString(await SHA256.HashDataAsync(flujo, ct)));
            }

            BaseRecuperada = conexion.Database;
        }
    }

    private sealed class CapturaObservada(CapturaIntegral captura, Observacion observacion) : ICapturaIntegral
    {
        public Task GenerarAsync(string destino, CancellationToken ct) => captura.GenerarAsync(destino, ct);

        public Task<ResultadoHerramienta> VerificarAsync(string ruta, CancellationToken ct) => captura.VerificarAsync(ruta, ct);

        public Task<ResultadoRestauracionPrueba> RestaurarEnPruebaAsync(string ruta, CancellationToken ct)
            => captura.RestaurarEnPruebaAsync(ruta, observacion.ComprobarAsync, ct);
    }
}
