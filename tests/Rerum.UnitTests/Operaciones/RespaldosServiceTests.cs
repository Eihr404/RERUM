using Rerum.Application.Configuration;
using Rerum.Application.Operaciones;
using Rerum.Application.Respaldos;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.UnitTests.Operaciones;

public sealed class RespaldosServiceTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 7, 3, 15, 0, TimeSpan.Zero);
    private static readonly string Carpeta = Path.Combine(Path.GetTempPath(), "rerum-respaldos-prueba");

    [Fact]
    public async Task GenerarCreaElNombreConNumeroFechaYHoraLocal()
    {
        Escenario escenario = new();

        RespaldoResultado respaldo = await escenario.Servicio().GenerarAsync();

        Assert.Equal(1, respaldo.Numero);
        Assert.Equal("respaldo001-06-12-2026-22-15.dump", respaldo.NombreArchivo);
        Assert.Equal(Path.Combine(Carpeta, "respaldo001-06-12-2026-22-15.dump"), respaldo.Ruta);
        Assert.True(respaldo.Verificado);
        Assert.Equal(2048, respaldo.TamanoBytes);
        Assert.Equal(10, respaldo.IdAdmin);
        Assert.Contains(Carpeta, escenario.Archivos.CarpetasCreadas);
        Assert.Contains("RESPALDOS:1", escenario.Unidad.Bloqueos);
    }

    [Fact]
    public async Task GenerarUsaElSiguienteNumero()
    {
        Escenario escenario = new();
        escenario.Unidad.Respaldos.Sembrar(Registro(1, 7, "respaldo007-01-12-2026-10-00.dump"));

        RespaldoResultado respaldo = await escenario.Servicio().GenerarAsync();

        Assert.Equal(8, respaldo.Numero);
        Assert.StartsWith("respaldo008-", respaldo.NombreArchivo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GenerarFallaSiPgDumpFallaYNoRegistraNada()
    {
        Escenario escenario = new();
        escenario.Herramientas.GenerarExitoso = false;

        ConflictoOperacionException error = await Assert.ThrowsAsync<ConflictoOperacionException>(
            () => escenario.Servicio().GenerarAsync());

        Assert.Contains("pg_dump falló", error.Message, StringComparison.Ordinal);
        Assert.Empty(escenario.Unidad.Respaldos.Elementos);
        Assert.Equal(1, escenario.Unidad.Reversiones);
    }

    [Fact]
    public async Task GenerarRechazaEspacioInsuficiente()
    {
        Escenario escenario = new();
        escenario.Archivos.Libre = 10 * 1024 * 1024;

        await Assert.ThrowsAsync<ConflictoOperacionException>(() => escenario.Servicio().GenerarAsync());
        Assert.Equal(0, escenario.Herramientas.Generados);
    }

    [Fact]
    public async Task VerificarMarcaInvalidoSiElArchivoNoExiste()
    {
        Escenario escenario = new();
        escenario.Unidad.Respaldos.Sembrar(Registro(1, 1, "respaldo001-01-12-2026-10-00.dump", verificado: true));

        VerificacionRespaldoResultado resultado = await escenario.Servicio().VerificarAsync(1);

        Assert.False(resultado.Valido);
        Assert.False(resultado.Respaldo.Verificado);
    }

    [Fact]
    public async Task VerificarUsaPgRestoreList()
    {
        Escenario escenario = new();
        Respaldo registro = Registro(1, 1, "respaldo001-01-12-2026-10-00.dump");
        escenario.Unidad.Respaldos.Sembrar(registro);
        escenario.Archivos.Agregar(registro.Ruta);

        VerificacionRespaldoResultado resultado = await escenario.Servicio().VerificarAsync(1);

        Assert.True(resultado.Valido);
        Assert.True(registro.Verificado);
    }

    [Fact]
    public async Task RestaurarEnPruebaMarcaVerificado()
    {
        Escenario escenario = new();
        Respaldo registro = Registro(1, 1, "respaldo001-01-12-2026-10-00.dump");
        escenario.Unidad.Respaldos.Sembrar(registro);
        escenario.Archivos.Agregar(registro.Ruta);

        ResultadoRestauracionPrueba resultado = await escenario.Servicio().RestaurarEnPruebaAsync(1);

        Assert.True(resultado.Exitoso);
        Assert.Equal(27, resultado.TablasRestauradas);
        Assert.True(registro.Verificado);
    }

    [Fact]
    public async Task RestaurarSobreVigenteExigeEscribirElNombreExacto()
    {
        Escenario escenario = new();
        Respaldo registro = Registro(1, 1, "respaldo001-01-12-2026-10-00.dump");
        escenario.Unidad.Respaldos.Sembrar(registro);
        escenario.Archivos.Agregar(registro.Ruta);

        await Assert.ThrowsAsync<ArgumentException>(
            () => escenario.Servicio().RestaurarSobreVigenteAsync(1, "si"));
        Assert.Equal(0, escenario.Herramientas.RestauracionesVigentes);
    }

    [Fact]
    public async Task RestaurarSobreVigenteGeneraRespaldoPrevioYConservaLosRegistros()
    {
        Escenario escenario = new();
        Respaldo registro = Registro(1, 1, "respaldo001-01-12-2026-10-00.dump");
        escenario.Unidad.Respaldos.Sembrar(registro);
        escenario.Archivos.Agregar(registro.Ruta);

        RestauracionVigenteResultado resultado = await escenario.Servicio()
            .RestaurarSobreVigenteAsync(1, " respaldo001-01-12-2026-10-00.dump ");

        Assert.Equal("respaldo001-01-12-2026-10-00.dump", resultado.Restaurado.NombreArchivo);
        Assert.Equal(2, resultado.RespaldoPrevio.Numero);
        Assert.Equal(1, escenario.Herramientas.RestauracionesVigentes);
        Assert.Equal(2, escenario.Herramientas.RegistrosConservados);
    }

    [Fact]
    public async Task RestaurarSobreVigenteNoSeEjecutaSiElRespaldoNoEsValido()
    {
        Escenario escenario = new();
        Respaldo registro = Registro(1, 1, "respaldo001-01-12-2026-10-00.dump");
        escenario.Unidad.Respaldos.Sembrar(registro);
        escenario.Archivos.Agregar(registro.Ruta);
        escenario.Herramientas.VerificarExitoso = false;

        await Assert.ThrowsAsync<ConflictoOperacionException>(() => escenario.Servicio()
            .RestaurarSobreVigenteAsync(1, "respaldo001-01-12-2026-10-00.dump"));
        Assert.Equal(0, escenario.Herramientas.RestauracionesVigentes);
        Assert.Single(escenario.Unidad.Respaldos.Elementos);
    }

    [Fact]
    public async Task AsistenteNoGestionaRespaldos()
    {
        Escenario escenario = new();

        await Assert.ThrowsAsync<AccesoOperacionDenegadoException>(() => escenario
            .Servicio(DatosOperaciones.Cuenta(20, RolUsuario.Asistente))
            .GenerarAsync());
    }

    private static Respaldo Registro(int id, int numero, string nombre, bool verificado = false)
        => new()
        {
            Id = id,
            Numero = numero,
            NombreArchivo = nombre,
            Ruta = Path.Combine(Carpeta, nombre),
            FechaHora = Ahora.AddDays(-1),
            TamanoBytes = 1024,
            IdAdmin = 10,
            Verificado = verificado
        };

    private sealed class Escenario
    {
        public Escenario()
        {
            Unidad.Usuarios.Sembrar(DatosOperaciones.Cuenta(10, RolUsuario.Admin));
            Herramientas = new HerramientasFalsas(Archivos);
        }

        public UnidadDeTrabajoOperaciones Unidad { get; } = new();

        public ComprobadorArchivosFalso Archivos { get; } = new();

        public HerramientasFalsas Herramientas { get; }

        public RespaldosService Servicio(Usuario? usuario = null)
            => new(
                Unidad,
                new ContextoUsuarioPrueba(usuario ?? DatosOperaciones.Cuenta(10, RolUsuario.Admin)),
                new RelojPrueba(Ahora),
                ZonaHorariaRerum.Desde("America/Guayaquil"),
                new RutasServidor(Path.GetTempPath(), Carpeta),
                Archivos,
                Herramientas);
    }

    private sealed class HerramientasFalsas(ComprobadorArchivosFalso archivos) : IHerramientasRespaldo
    {
        public bool GenerarExitoso { get; set; } = true;

        public bool VerificarExitoso { get; set; } = true;

        public int Generados { get; private set; }

        public int RestauracionesVigentes { get; private set; }

        public int RegistrosConservados { get; private set; }

        public Task<ResultadoHerramienta> GenerarAsync(string rutaArchivo, CancellationToken cancellationToken)
        {
            Generados++;
            if (!GenerarExitoso)
            {
                return Task.FromResult(new ResultadoHerramienta(false, "pg_dump falló"));
            }

            archivos.Agregar(rutaArchivo, 2048);
            return Task.FromResult(new ResultadoHerramienta(true, "ok"));
        }

        public Task<ResultadoHerramienta> VerificarAsync(string rutaArchivo, CancellationToken cancellationToken)
            => Task.FromResult(new ResultadoHerramienta(VerificarExitoso, VerificarExitoso ? "ok" : "archivo dañado"));

        public Task<ResultadoRestauracionPrueba> RestaurarEnPruebaAsync(
            string rutaArchivo,
            CancellationToken cancellationToken)
            => Task.FromResult(new ResultadoRestauracionPrueba(true, "rerum_prueba_restauracion", 27, "ok"));

        public Task<ResultadoHerramienta> RestaurarSobreVigenteAsync(
            string rutaArchivo,
            IReadOnlyList<RegistroRespaldo> registrosAConservar,
            CancellationToken cancellationToken)
        {
            RestauracionesVigentes++;
            RegistrosConservados = registrosAConservar.Count;
            return Task.FromResult(new ResultadoHerramienta(true, "ok"));
        }
    }
}
