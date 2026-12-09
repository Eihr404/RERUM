using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Rerum.Application.Abstractions;
using Rerum.Application.Auditorias;
using Rerum.Application.Configuration;
using Rerum.Application.Exportacion;
using Rerum.Application.Indicadores;
using Rerum.Application.Seguridad;
using Rerum.Contracts.Aprobaciones;
using Rerum.Contracts.Catalogos;
using Rerum.Contracts.Comun;
using Rerum.Contracts.Productos;
using Rerum.Contracts.Usuarios;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Infrastructure.Autenticacion;
using Rerum.Infrastructure.Exportacion;
using Rerum.Infrastructure.Persistence;
using Rerum.Server.Autenticacion;
using Rerum.Server.Autorizacion;
using Rerum.Server.Configuration;
using Rerum.Server.Endpoints;

namespace Rerum.IntegrationTests;

public sealed class AutenticacionFlujoApiTests
{
    private const string PasswordBase = "ClaveSegura2026!";
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task TransferenciaPresidencialSoloPermitePresidenteYActualizaPermisosYSesionEnLaApi()
    {
        await using var entorno = await EntornoAuthApi.CrearAsync();
        Usuario presidente = entorno.SembrarUsuario("presidente.transferencia", RolUsuario.Admin, PasswordBase, esPresidente: true);
        Usuario administrador = entorno.SembrarUsuario("admin.transferencia", RolUsuario.Admin, PasswordBase);
        Usuario asistente = entorno.SembrarUsuario("asistente.transferencia", RolUsuario.Asistente, PasswordBase);
        LoginResponse? sesionPresidente = await entorno.LoginOkAsync(presidente.Username, PasswordBase);
        LoginResponse? sesionAdministrador = await entorno.LoginOkAsync(administrador.Username, PasswordBase);
        LoginResponse? sesionAsistente = await entorno.LoginOkAsync(asistente.Username, PasswordBase);
        Assert.NotNull(sesionPresidente);
        Assert.NotNull(sesionAdministrador);
        Assert.NotNull(sesionAsistente);

        var solicitud = new TransferirPresidenciaRequest
        {
            IdDestinatario = administrador.Id,
            PasswordActual = PasswordBase
        };
        using var adminProhibido = await entorno.EnviarConTokenAsync(
            HttpMethod.Post, "/usuarios/transferir-presidencia", sesionAdministrador.Token, solicitud);
        Assert.Equal(HttpStatusCode.Conflict, adminProhibido.StatusCode);
        using var asistenteProhibido = await entorno.EnviarConTokenAsync(
            HttpMethod.Post, "/usuarios/transferir-presidencia", sesionAsistente.Token, solicitud);
        Assert.Equal(HttpStatusCode.Forbidden, asistenteProhibido.StatusCode);
        using var horaAntes = await entorno.EnviarConTokenAsync(HttpMethod.Post, "/api/hora-limite", sesionAdministrador.Token);
        Assert.Equal(HttpStatusCode.Forbidden, horaAntes.StatusCode);
        using var destinoAsistente = await entorno.EnviarConTokenAsync(HttpMethod.Post,
            "/usuarios/transferir-presidencia", sesionPresidente.Token,
            solicitud with { IdDestinatario = asistente.Id });
        Assert.Equal(HttpStatusCode.Conflict, destinoAsistente.StatusCode);
        using var destinoActual = await entorno.EnviarConTokenAsync(HttpMethod.Post,
            "/usuarios/transferir-presidencia", sesionPresidente.Token,
            solicitud with { IdDestinatario = presidente.Id });
        Assert.Equal(HttpStatusCode.Conflict, destinoActual.StatusCode);

        using var passwordIncorrecta = await entorno.EnviarConTokenAsync(HttpMethod.Post,
            "/usuarios/transferir-presidencia", sesionPresidente.Token,
            solicitud with { PasswordActual = "Contraseña incorrecta" });
        Assert.Equal(HttpStatusCode.Conflict, passwordIncorrecta.StatusCode);
        RespuestaError? errorConfirmacion = await passwordIncorrecta.Content.ReadFromJsonAsync<RespuestaError>(OpcionesJson);
        Assert.Equal("confirmacion_fallida", errorConfirmacion?.Codigo);
        using var sesionPresidencialVigente = await entorno.EnviarConTokenAsync(
            HttpMethod.Get, "/auth/me", sesionPresidente.Token);
        Assert.Equal(HttpStatusCode.OK, sesionPresidencialVigente.StatusCode);
        using var sesionInvalida = await entorno.EnviarConTokenAsync(
            HttpMethod.Get, "/auth/me", "token-presidencial-invalido");
        Assert.Equal(HttpStatusCode.Unauthorized, sesionInvalida.StatusCode);
        Assert.Equal(1, presidente.IntentosFallidos);
        Auditoria falloAutenticacion = Assert.Single(await entorno.Unidad.Auditoria.ListarAsync(),
            item => item.Accion == "TRANSFERENCIA_PRESIDENCIA_FALLIDA");
        Assert.DoesNotContain("Contraseña incorrecta", falloAutenticacion.DatosDespues, StringComparison.Ordinal);

        using var transferencia = await entorno.EnviarConTokenAsync(
            HttpMethod.Post, "/usuarios/transferir-presidencia", sesionPresidente.Token, solicitud);
        Assert.Equal(HttpStatusCode.OK, transferencia.StatusCode);
        Assert.False(presidente.EsPresidente);
        Assert.Equal(0, presidente.IntentosFallidos);
        Assert.True(administrador.EsPresidente);
        Assert.Single(await entorno.Unidad.Auditoria.ListarAsync(), item => item.Accion == "PRESIDENCIA_TRANSFERIDA");
        using var sesionAnterior = await entorno.EnviarConTokenAsync(HttpMethod.Post, "/api/hora-limite", sesionPresidente.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, sesionAnterior.StatusCode);
        using var nuevoPermiso = await entorno.EnviarConTokenAsync(HttpMethod.Post, "/api/hora-limite", sesionAdministrador.Token);
        Assert.Equal(HttpStatusCode.NoContent, nuevoPermiso.StatusCode);
    }

    [Fact]
    public async Task InicioOperativoEsAutorizadoParaAsistenteYReportesAdministrativosSeDeniegan()
    {
        await using var entorno = await EntornoAuthApi.CrearAsync();
        Usuario administrador = entorno.SembrarUsuario("admin.indicadores", RolUsuario.Admin, PasswordBase);
        Usuario asistente = entorno.SembrarUsuario("asistente.indicadores", RolUsuario.Asistente, PasswordBase);
        LoginResponse? loginAdmin = await entorno.LoginOkAsync(administrador.Username, PasswordBase);
        LoginResponse? loginAsistente = await entorno.LoginOkAsync(asistente.Username, PasswordBase);
        Assert.NotNull(loginAdmin);
        Assert.NotNull(loginAsistente);

        using HttpResponseMessage inicio = await entorno.EnviarConTokenAsync(HttpMethod.Get,
            "/indicadores/inicio?desde=2026-12-01&hasta=2026-12-07", loginAsistente.Token);
        using HttpResponseMessage alertas = await entorno.EnviarConTokenAsync(HttpMethod.Get,
            "/indicadores/alertas/stock", loginAsistente.Token);
        using HttpResponseMessage reportesAsistente = await entorno.EnviarConTokenAsync(HttpMethod.Get,
            "/indicadores/reportes?desde=2026-12-01&hasta=2026-12-07", loginAsistente.Token);
        using HttpResponseMessage reportesAdmin = await entorno.EnviarConTokenAsync(HttpMethod.Get,
            "/indicadores/reportes?desde=2026-12-01&hasta=2026-12-07", loginAdmin.Token);
        using HttpResponseMessage excelAsistente = await entorno.EnviarConTokenAsync(HttpMethod.Get,
            "/indicadores/resumen/excel?desde=2026-12-01&hasta=2026-12-07", loginAsistente.Token);
        using HttpResponseMessage excelAdmin = await entorno.EnviarConTokenAsync(HttpMethod.Get,
            "/indicadores/resumen/excel?desde=2026-12-01&hasta=2026-12-07", loginAdmin.Token);

        Assert.Equal(HttpStatusCode.OK, inicio.StatusCode);
        Assert.Equal(HttpStatusCode.OK, alertas.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, reportesAsistente.StatusCode);
        Assert.Equal(HttpStatusCode.OK, reportesAdmin.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, excelAsistente.StatusCode);
        Assert.Equal(HttpStatusCode.OK, excelAdmin.StatusCode);
        using var libro = new XLWorkbook(new MemoryStream(await excelAdmin.Content.ReadAsByteArrayAsync()));
        Assert.Equal(0, libro.Worksheet("ResumenIndicadores").Cell(2, 2).GetValue<int>());
    }

    [Theory]
    [InlineData("restaurar")]
    public async Task RestauracionSobreLaBaseVigentePermaneceBloqueadaInclusoParaAdministrador(string operacion)
    {
        await using var entorno = await EntornoAuthApi.CrearAsync();
        entorno.SembrarUsuario("admin.respaldo", RolUsuario.Admin, PasswordBase);
        var admin = await entorno.LoginOkAsync("admin.respaldo", PasswordBase);
        Assert.NotNull(admin);
        using var respuesta = await entorno.EnviarConTokenAsync(HttpMethod.Post, $"/respaldos/1/{operacion}", admin.Token);
        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        var error = await respuesta.Content.ReadFromJsonAsync<RespuestaError>();
        Assert.Equal("restauracion_deshabilitada", error?.Codigo);
    }


    [Fact]
    public async Task CatalogosExigenAdministradorYPermitenCrearBuscarEditarYRechazarDuplicados()
    {
        const string ruta = "/api/catalogos/medidas";
        await using var entorno = await EntornoAuthApi.CrearAsync();
        entorno.SembrarUsuario("admin.catalogo", RolUsuario.Admin, PasswordBase);
        entorno.SembrarUsuario("asistente.catalogo", RolUsuario.Asistente, PasswordBase);
        var admin = await entorno.LoginOkAsync("admin.catalogo", PasswordBase);
        var asistente = await entorno.LoginOkAsync("asistente.catalogo", PasswordBase);
        Assert.NotNull(admin);
        Assert.NotNull(asistente);

        using var prohibido = await entorno.EnviarConTokenAsync(HttpMethod.Get, ruta, asistente.Token);
        Assert.Equal(HttpStatusCode.Forbidden, prohibido.StatusCode);
        var datos = new GuardarCatalogoSimpleRequest { Nombre = " Litro " };
        using var escrituraProhibida = await entorno.EnviarConTokenAsync(HttpMethod.Post, ruta, asistente.Token, datos);
        Assert.Equal(HttpStatusCode.Forbidden, escrituraProhibida.StatusCode);
        using var alta = await entorno.EnviarConTokenAsync(HttpMethod.Post, ruta, admin.Token, datos);
        Assert.Equal(HttpStatusCode.Created, alta.StatusCode);
        var medida = await alta.Content.ReadFromJsonAsync<MedidaDto>();
        Assert.NotNull(medida);
        Assert.Equal("Litro", medida.Nombre);

        using var duplicado = await entorno.EnviarConTokenAsync(HttpMethod.Post, ruta, admin.Token, datos);
        Assert.Equal(HttpStatusCode.Conflict, duplicado.StatusCode);
        var conflicto = await duplicado.Content.ReadFromJsonAsync<RespuestaError>();
        Assert.Equal("catalogo_duplicado", conflicto?.Codigo);

        using var invalidos = await entorno.EnviarConTokenAsync(HttpMethod.Post, ruta, admin.Token,
            new GuardarCatalogoSimpleRequest());
        Assert.Equal(HttpStatusCode.BadRequest, invalidos.StatusCode);
        var error = await invalidos.Content.ReadFromJsonAsync<RespuestaError>();
        Assert.Contains("Nombre", error!.Errores.Keys);

        using var edicion = await entorno.EnviarConTokenAsync(HttpMethod.Put, ruta + "/1", admin.Token,
            new GuardarCatalogoSimpleRequest { Nombre = "Kilogramo" });
        Assert.Equal(HttpStatusCode.OK, edicion.StatusCode);
        using var consulta = await entorno.EnviarConTokenAsync(HttpMethod.Get, ruta + "?buscar=gramo", admin.Token);
        var pagina = await consulta.Content.ReadFromJsonAsync<RespuestaPaginada<MedidaDto>>();
        Assert.Equal("Kilogramo", Assert.Single(pagina!.Elementos).Nombre);
        using var borrar = await entorno.EnviarConTokenAsync(HttpMethod.Delete, ruta + "/1", admin.Token);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, borrar.StatusCode);
    }

    private sealed class MedidasMemoria : IMedidaRepositorio
    {
        private readonly List<Medida> _datos = [];

        public IQueryable<Medida> Consultar() => _datos.AsQueryable();
        public Task<IReadOnlyList<Medida>> ListarAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Medida>>(_datos);
        public Task<Medida?> ObtenerPorIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult(_datos.SingleOrDefault(item => item.Id == id));

        public Task AgregarAsync(Medida entidad, CancellationToken cancellationToken = default)
        {
            entidad.Id = _datos.Count + 1;
            _datos.Add(entidad);
            return Task.CompletedTask;
        }

        public Task<int> EditarCatalogoAsync(int id, string nombre, CancellationToken ct)
        {
            _datos.Single(item => item.Id == id).Nombre = nombre;
            return Task.FromResult(1);
        }

        public void Actualizar(Medida entidad) => throw new NotSupportedException();
        public void Eliminar(Medida entidad) => throw new NotSupportedException();
    }

    [Fact]
    public async Task ProductosBloqueanEscrituraDeAsistenteYCamposDeStock()
    {
        const string ruta = "/api/productos/detalle?codigo=CANONICO";
        await using var entorno = await EntornoAuthApi.CrearAsync();
        entorno.SembrarUsuario("admin.producto", RolUsuario.Admin, PasswordBase);
        entorno.SembrarUsuario("asistente.producto", RolUsuario.Asistente, PasswordBase);
        var admin = await entorno.LoginOkAsync("admin.producto", PasswordBase);
        var asistente = await entorno.LoginOkAsync("asistente.producto", PasswordBase);
        Assert.NotNull(admin);
        Assert.NotNull(asistente);
        using var prohibido = await entorno.EnviarConTokenAsync(HttpMethod.Put, ruta, asistente.Token,
            new EditarDatosProductoRequest(1, "Válido", null, null, null, 0, null));
        Assert.Equal(HttpStatusCode.Forbidden, prohibido.StatusCode);
        using var stock = await entorno.EnviarConTokenAsync(HttpMethod.Put, ruta, admin.Token,
            new { IdCategoria = 1, Nombre = "Válido", StockMinimo = 0, CantidadActual = 5 });
        Assert.Equal(HttpStatusCode.BadRequest, stock.StatusCode);
        using var filtro = await entorno.EnviarConTokenAsync(HttpMethod.Get, "/api/productos?tipo=OTRO", asistente.Token);
        Assert.Equal(HttpStatusCode.BadRequest, filtro.StatusCode);
        using var alta = await entorno.EnviarConTokenAsync(HttpMethod.Post, "/api/productos", admin.Token);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, alta.StatusCode);
    }

    [Fact]
    public async Task AdquisicionesRestringenRolesYValidanDatosAntesDePersistir()
    {
        await using var entorno = await EntornoAuthApi.CrearAsync();
        entorno.SembrarUsuario("admin.adquisiciones", RolUsuario.Admin, PasswordBase);
        entorno.SembrarUsuario("asistente.adquisiciones", RolUsuario.Asistente, PasswordBase);
        var admin = await entorno.LoginOkAsync("admin.adquisiciones", PasswordBase);
        var asistente = await entorno.LoginOkAsync("asistente.adquisiciones", PasswordBase);
        Assert.NotNull(admin);
        Assert.NotNull(asistente);

        using var proveedores = await entorno.EnviarConTokenAsync(HttpMethod.Get, "/api/proveedores", asistente.Token);
        Assert.Equal(HttpStatusCode.Forbidden, proveedores.StatusCode);
        using var compras = await entorno.EnviarConTokenAsync(HttpMethod.Post, "/api/compras", asistente.Token, new { });
        Assert.Equal(HttpStatusCode.Forbidden, compras.StatusCode);
        using var vacia = await entorno.EnviarConTokenAsync(HttpMethod.Post, "/api/compras", admin.Token, new { });
        Assert.Equal(HttpStatusCode.BadRequest, vacia.StatusCode);
        using var mezcla = await entorno.EnviarConTokenAsync(HttpMethod.Post, "/api/compras", admin.Token,
            new
            {
                IdProveedor = 1,
                Fecha = "2026-12-07",
                ConfirmarAltas = true,
                Detalles = new[] {
                new { CodigoBarras = "EXISTENTE", Cantidad = 1, PrecioUnitario = 1, ProductoNuevo = (object?)null },
                new { CodigoBarras = "", Cantidad = 1, PrecioUnitario = 1, ProductoNuevo = (object?)new { IdCategoria = 1, Nombre = "Alta", Tipo = "Activo" } }
            }
            });
        Assert.Equal(HttpStatusCode.BadRequest, mezcla.StatusCode);
        Assert.Contains("Detalles", (await mezcla.Content.ReadFromJsonAsync<RespuestaError>())!.Errores.Keys);
        using var estado = await entorno.EnviarConTokenAsync(HttpMethod.Get, "/api/compras?estado=OTRO", admin.Token);
        Assert.Equal(HttpStatusCode.BadRequest, estado.StatusCode);
        using var proveedor = await entorno.EnviarConTokenAsync(HttpMethod.Post, "/api/proveedores", admin.Token, new { });
        Assert.Equal(HttpStatusCode.BadRequest, proveedor.StatusCode);
        using var telefono = await entorno.EnviarConTokenAsync(HttpMethod.Post, "/api/proveedores", admin.Token,
            new { Codigo = "PRUEBA", Nombre = "Prueba", Telefono = "abc" });
        Assert.Equal(HttpStatusCode.BadRequest, telefono.StatusCode);
        Assert.Contains("Telefono", (await telefono.Content.ReadFromJsonAsync<RespuestaError>())!.Errores.Keys);
        using var correo = await entorno.EnviarConTokenAsync(HttpMethod.Post, "/api/proveedores", admin.Token,
            new { Codigo = "PRUEBA", Nombre = "Prueba", Telefono = "0991234567", CorreoContacto = "invalido" });
        Assert.Equal(HttpStatusCode.BadRequest, correo.StatusCode);
        Assert.Contains("CorreoContacto", (await correo.Content.ReadFromJsonAsync<RespuestaError>())!.Errores.Keys);
        using var borrar = await entorno.EnviarConTokenAsync(HttpMethod.Delete, "/api/proveedores/1", admin.Token);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, borrar.StatusCode);
    }

    [Fact]
    public async Task MovimientosValidanContratoYReservanLaAprobacionAlAdministrador()
    {
        await using var entorno = await EntornoAuthApi.CrearAsync();
        entorno.SembrarUsuario("asistente.movimientos", RolUsuario.Asistente, PasswordBase);
        var asistente = await entorno.LoginOkAsync("asistente.movimientos", PasswordBase);
        Assert.NotNull(asistente);
        using var filtro = await entorno.EnviarConTokenAsync(HttpMethod.Get, "/api/movimientos?tipo=NO_VALIDO", asistente.Token);
        Assert.Equal(HttpStatusCode.BadRequest, filtro.StatusCode);
        using var registro = await entorno.EnviarConTokenAsync(HttpMethod.Post, "/api/movimientos", asistente.Token,
            new { Tipo = "SALIDA", IdTrabajador = 1, Detalles = new object?[] { null } });
        Assert.Equal(HttpStatusCode.BadRequest, registro.StatusCode);
        using var aprobar = await entorno.EnviarConTokenAsync(HttpMethod.Post, "/aprobaciones/movimientos/1/aprobar", asistente.Token);
        Assert.Equal(HttpStatusCode.Forbidden, aprobar.StatusCode);
    }

    [Fact]
    public async Task DocumentosExigenSesionYPermisoDeEscritura()
    {
        await using var entorno = await EntornoAuthApi.CrearAsync();
        entorno.SembrarUsuario("asistente.documentos", RolUsuario.Asistente, PasswordBase, soloLectura: true);
        var sesion = await entorno.LoginOkAsync("asistente.documentos", PasswordBase);
        Assert.NotNull(sesion);
        using var descarga = await entorno.EnviarConTokenAsync(HttpMethod.Get, "/prestamos/1/documentos/1/contenido", "token-invalido");
        Assert.Equal(HttpStatusCode.Unauthorized, descarga.StatusCode);
        using var carga = await entorno.EnviarConTokenAsync(HttpMethod.Post, "/prestamos/1/documentos/adjuntar", sesion.Token,
            new { Nombre = "acta.pdf", Contenido = "%PDF-"u8.ToArray() });
        Assert.Equal(HttpStatusCode.Forbidden, carga.StatusCode);
    }

    private sealed class ConsultaAuditoriaPruebas : IConsultaAuditoria
    {
        public Task<(IReadOnlyList<RegistroAuditoria> Registros, int Total)> ListarAsync(
            FiltroAuditoria filtro, CancellationToken cancellationToken)
        {
            Assert.Equal(1, filtro.Actor);
            Assert.Equal("LOGIN", filtro.Accion);
            Assert.Equal("ADMINISTRACION", filtro.Entidad);
            return Task.FromResult<(IReadOnlyList<RegistroAuditoria>, int)>(([], 0));
        }

        public Task<DetalleRegistroAuditoria?> ObtenerDetalleAsync(long id, CancellationToken cancellationToken)
            => Task.FromResult<DetalleRegistroAuditoria?>(null);
    }

    [Fact]
    public async Task AuditoriaExigeAdministradorYValidaFiltrosSinAceptarEscrituras()
    {
        await using var entorno = await EntornoAuthApi.CrearAsync();
        entorno.SembrarUsuario("admin.audit", RolUsuario.Admin, PasswordBase);
        entorno.SembrarUsuario("asistente.audit", RolUsuario.Asistente, PasswordBase);
        var admin = await entorno.LoginOkAsync("admin.audit", PasswordBase);
        var asistente = await entorno.LoginOkAsync("asistente.audit", PasswordBase);
        Assert.NotNull(admin);
        Assert.NotNull(asistente);

        using var prohibida = await entorno.EnviarConTokenAsync(HttpMethod.Get, "/auditoria", asistente.Token);
        Assert.Equal(HttpStatusCode.Forbidden, prohibida.StatusCode);
        using var invalida = await entorno.EnviarConTokenAsync(HttpMethod.Get, "/auditoria?tamanoPagina=101", admin.Token);
        Assert.Equal(HttpStatusCode.BadRequest, invalida.StatusCode);
        var error = await invalida.Content.ReadFromJsonAsync<RespuestaError>();
        Assert.NotNull(error);
        Assert.Contains("tamanoPagina", error.Errores.Keys);
        using var aceptada = await entorno.EnviarConTokenAsync(HttpMethod.Get,
            "/auditoria?actor=1&pagina=2&accion=%20Login%20&entidad=administracion", admin.Token);
        Assert.Equal(HttpStatusCode.OK, aceptada.StatusCode);
        var pagina = await aceptada.Content.ReadFromJsonAsync<RespuestaPaginada<AuditoriaDto>>();
        Assert.Equal(2, pagina?.Pagina);
        using var escribir = await entorno.EnviarConTokenAsync(HttpMethod.Delete, "/auditoria/1", admin.Token);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, escribir.StatusCode);
    }

    [Fact]
    public async Task FlujoCompletoLoginMeLogoutYSegundaSesion()
    {
        await using var entorno = await EntornoAuthApi.CrearAsync();
        entorno.SembrarUsuario("admin.prueba", RolUsuario.Admin, PasswordBase);

        // 1. Login correcto devuelve 200 y token utilizable.
        LoginResponse? login = await entorno.LoginOkAsync("admin.prueba", PasswordBase);
        Assert.NotNull(login);
        Assert.False(login.DebeCambiarPassword);
        Assert.Equal("admin.prueba", login.Usuario.Usuario);

        // 2. Segunda sesión simultánea devuelve 409 sesion_activa y no cierra la primera.
        (HttpStatusCode estadoSegunda, RespuestaError? errorSegunda) =
            await entorno.PostErrorAsync("/auth/login", new LoginRequest
            {
                Usuario = "admin.prueba",
                Password = PasswordBase
            });
        Assert.Equal(HttpStatusCode.Conflict, estadoSegunda);
        Assert.Equal("sesion_activa", errorSegunda?.Codigo);

        // 3. La primera sesión sigue funcionando en /auth/me.
        using HttpResponseMessage meRespuesta = await entorno.EnviarConTokenAsync(
            HttpMethod.Get,
            "/auth/me",
            login.Token);
        Assert.Equal(HttpStatusCode.OK, meRespuesta.StatusCode);

        // 4. Logout cierra la sesión (204) e invalida el token (401).
        using HttpResponseMessage logoutRespuesta = await entorno.EnviarConTokenAsync(
            HttpMethod.Post,
            "/auth/logout",
            login.Token);
        Assert.Equal(HttpStatusCode.NoContent, logoutRespuesta.StatusCode);

        using HttpResponseMessage mePostLogout = await entorno.EnviarConTokenAsync(
            HttpMethod.Get,
            "/auth/me",
            login.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, mePostLogout.StatusCode);

        // 5. Tras cerrar sesión, un nuevo login vuelve a funcionar.
        LoginResponse? relogin = await entorno.LoginOkAsync("admin.prueba", PasswordBase);
        Assert.NotNull(relogin);
        Assert.NotEqual(login.Token, relogin.Token);
    }

    [Fact]
    public async Task CredencialesInvalidasUsuarioInexistenteYCuentaInactivaCompartenRespuestaGenerica()
    {
        await using var entorno = await EntornoAuthApi.CrearAsync();
        entorno.SembrarUsuario("activo", RolUsuario.Asistente, PasswordBase, activo: true);
        entorno.SembrarUsuario("inactivo", RolUsuario.Asistente, PasswordBase, activo: false);

        (HttpStatusCode e1, RespuestaError? err1) = await entorno.PostErrorAsync("/auth/login", new LoginRequest
        {
            Usuario = "activo",
            Password = "ClaveIncorrecta2026!"
        });
        (HttpStatusCode e2, RespuestaError? err2) = await entorno.PostErrorAsync("/auth/login", new LoginRequest
        {
            Usuario = "no.existe",
            Password = PasswordBase
        });
        (HttpStatusCode e3, RespuestaError? err3) = await entorno.PostErrorAsync("/auth/login", new LoginRequest
        {
            Usuario = "inactivo",
            Password = PasswordBase
        });

        Assert.Equal(HttpStatusCode.Unauthorized, e1);
        Assert.Equal(HttpStatusCode.Unauthorized, e2);
        Assert.Equal(HttpStatusCode.Unauthorized, e3);
        Assert.Equal("credenciales_invalidas", err1?.Codigo);
        Assert.Equal(err1?.Codigo, err2?.Codigo);
        Assert.Equal(err1?.Mensaje, err2?.Mensaje);
        Assert.Equal(err1?.Codigo, err3?.Codigo);
        Assert.Equal(err1?.Mensaje, err3?.Mensaje);
    }

    [Fact]
    public async Task AsistenteNoPuedeConsultarLaBandejaNiUsarPoliticaAdministrativa()
    {
        await using var entorno = await EntornoAuthApi.CrearAsync();
        entorno.SembrarUsuario("asistente", RolUsuario.Asistente, PasswordBase);
        LoginResponse? login = await entorno.LoginOkAsync("asistente", PasswordBase);
        Assert.NotNull(login);

        using HttpResponseMessage bandeja = await entorno.EnviarConTokenAsync(
            HttpMethod.Get,
            "/aprobaciones/pendientes",
            login.Token);
        using HttpResponseMessage admin = await entorno.EnviarConTokenAsync(
            HttpMethod.Post,
            "/api/solo-administrador",
            login.Token);

        Assert.Equal(HttpStatusCode.Forbidden, bandeja.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, admin.StatusCode);
    }

    [Fact]
    public async Task AsistenteNoPuedeConsultarNiModificarUsuarios()
    {
        await using var entorno = await EntornoAuthApi.CrearAsync();
        entorno.SembrarUsuario("asistente", RolUsuario.Asistente, PasswordBase);
        LoginResponse? login = await entorno.LoginOkAsync("asistente", PasswordBase);
        Assert.NotNull(login);

        using HttpResponseMessage lista = await entorno.EnviarConTokenAsync(
            HttpMethod.Get, "/usuarios", login.Token);
        using HttpResponseMessage alta = await entorno.EnviarConTokenAsync(
            HttpMethod.Post,
            "/usuarios",
            login.Token,
            new CrearUsuarioRequest
            {
                Cedula = "0102030499",
                Nombres = "Cuenta no autorizada",
                Rol = "r_asistente",
                Usuario = "no.autorizada",
                PasswordTemporal = PasswordBase
            });

        Assert.Equal(HttpStatusCode.Forbidden, lista.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, alta.StatusCode);
    }

    [Fact]
    public async Task AdministradorPuedeCrearFiltrarEditarYRestablecerCuenta()
    {
        await using var entorno = await EntornoAuthApi.CrearAsync();
        entorno.SembrarUsuario("admin", RolUsuario.Admin, PasswordBase, esPresidente: true);
        LoginResponse? login = await entorno.LoginOkAsync("admin", PasswordBase);
        Assert.NotNull(login);

        using HttpResponseMessage alta = await entorno.EnviarConTokenAsync(
            HttpMethod.Post,
            "/usuarios",
            login.Token,
            new CrearUsuarioRequest
            {
                Cedula = "0102030499",
                Nombres = "María Ayala",
                Telefono = "0991234567",
                Cargo = "Asistente",
                Rol = "r_asistente",
                Usuario = "maria.ayala",
                PasswordTemporal = "ClaveTemporal2026!"
            });
        UsuarioDto? creada = await alta.Content.ReadFromJsonAsync<UsuarioDto>(OpcionesJson);
        Assert.Equal(HttpStatusCode.Created, alta.StatusCode);
        Assert.NotNull(creada);
        Assert.DoesNotContain("ClaveTemporal2026!", await alta.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        using HttpResponseMessage lista = await entorno.EnviarConTokenAsync(
            HttpMethod.Get,
            "/usuarios?nombre=Mar%C3%ADa&rol=r_asistente&activo=true",
            login.Token);
        UsuarioDto[]? resultado = await lista.Content.ReadFromJsonAsync<UsuarioDto[]>(OpcionesJson);
        Assert.Equal(HttpStatusCode.OK, lista.StatusCode);
        Assert.Single(resultado!);
        Assert.Equal("maria.ayala", resultado![0].Usuario);

        using HttpResponseMessage edicion = await entorno.EnviarConTokenAsync(
            HttpMethod.Put,
            $"/usuarios/{creada.Id}",
            login.Token,
            new ActualizarUsuarioRequest
            {
                Nombres = "María Ayala",
                Telefono = "0991234567",
                Cargo = "Asistente",
                Activo = true,
                SoloLectura = true
            });
        UsuarioDto? actualizada = await edicion.Content.ReadFromJsonAsync<UsuarioDto>(OpcionesJson);
        Assert.Equal(HttpStatusCode.OK, edicion.StatusCode);
        Assert.True(actualizada?.SoloLectura);

        using HttpResponseMessage reset = await entorno.EnviarConTokenAsync(
            HttpMethod.Post,
            $"/usuarios/{creada.Id}/restablecer-password",
            login.Token,
            new RestablecerPasswordUsuarioRequest { PasswordTemporal = "OtraClaveTemporal2026!" });
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
    }

    [Fact]
    public async Task JerarquiaPresidencialLimitaAltasYCambioDeRolRevocaSesionYAplicaPermisosNuevos()
    {
        await using var entorno = await EntornoAuthApi.CrearAsync();
        Usuario presidente = entorno.SembrarUsuario("presidente.jerarquia", RolUsuario.Admin, PasswordBase, esPresidente: true);
        Usuario administrador = entorno.SembrarUsuario("admin.jerarquia", RolUsuario.Admin, PasswordBase);
        Usuario asistente = entorno.SembrarUsuario(
            "asistente.jerarquia", RolUsuario.Asistente, PasswordBase, debeCambiarPassword: true);
        LoginResponse? sesionPresidente = await entorno.LoginOkAsync(presidente.Username, PasswordBase);
        LoginResponse? sesionAdmin = await entorno.LoginOkAsync(administrador.Username, PasswordBase);
        LoginResponse? sesionAsistente = await entorno.LoginOkAsync(asistente.Username, PasswordBase);
        Assert.NotNull(sesionPresidente);
        Assert.NotNull(sesionAdmin);
        Assert.NotNull(sesionAsistente);

        CrearUsuarioRequest nuevaCuenta = new()
        {
            Cedula = "0102030491",
            Nombres = "Administrador nuevo",
            Rol = "r_admin",
            Usuario = "admin.nuevo.jerarquia",
            PasswordTemporal = "ClaveTemporal2026!"
        };
        using HttpResponseMessage altaProhibida = await entorno.EnviarConTokenAsync(
            HttpMethod.Post, "/usuarios", sesionAdmin.Token, nuevaCuenta);
        Assert.Equal(HttpStatusCode.Forbidden, altaProhibida.StatusCode);

        using HttpResponseMessage altaPresidencial = await entorno.EnviarConTokenAsync(
            HttpMethod.Post, "/usuarios", sesionPresidente.Token, nuevaCuenta);
        Assert.Equal(HttpStatusCode.Created, altaPresidencial.StatusCode);

        using HttpResponseMessage cambioDenegado = await entorno.EnviarConTokenAsync(
            HttpMethod.Post, $"/usuarios/{asistente.Id}/cambiar-rol", sesionAdmin.Token,
            new CambiarRolUsuarioRequest { Rol = "r_admin", PasswordActual = PasswordBase });
        Assert.Equal(HttpStatusCode.Forbidden, cambioDenegado.StatusCode);
        using HttpResponseMessage cambioAsistenteDenegado = await entorno.EnviarConTokenAsync(
            HttpMethod.Post, $"/usuarios/{asistente.Id}/cambiar-rol", sesionAsistente.Token,
            new CambiarRolUsuarioRequest { Rol = "r_admin", PasswordActual = PasswordBase });
        Assert.Equal(HttpStatusCode.Forbidden, cambioAsistenteDenegado.StatusCode);

        using HttpResponseMessage passwordIncorrecta = await entorno.EnviarConTokenAsync(
            HttpMethod.Post, $"/usuarios/{asistente.Id}/cambiar-rol", sesionPresidente.Token,
            new CambiarRolUsuarioRequest { Rol = "r_admin", PasswordActual = "Incorrecta2026!" });
        Assert.Equal(HttpStatusCode.Conflict, passwordIncorrecta.StatusCode);
        RespuestaError? errorConfirmacion = await passwordIncorrecta.Content.ReadFromJsonAsync<RespuestaError>(OpcionesJson);
        Assert.Equal("confirmacion_fallida", errorConfirmacion?.Codigo);
        Assert.Equal(RolUsuario.Asistente, asistente.Rol);
        using HttpResponseMessage sesionPresidencialVigente = await entorno.EnviarConTokenAsync(
            HttpMethod.Get, "/auth/me", sesionPresidente.Token);
        Assert.Equal(HttpStatusCode.OK, sesionPresidencialVigente.StatusCode);
        using HttpResponseMessage sesionObjetivoVigente = await entorno.EnviarConTokenAsync(
            HttpMethod.Get, "/auth/me", sesionAsistente.Token);
        Assert.Equal(HttpStatusCode.OK, sesionObjetivoVigente.StatusCode);

        using HttpResponseMessage propioProhibido = await entorno.EnviarConTokenAsync(
            HttpMethod.Post, $"/usuarios/{presidente.Id}/cambiar-rol", sesionPresidente.Token,
            new CambiarRolUsuarioRequest { Rol = "r_asistente", PasswordActual = PasswordBase });
        Assert.Equal(HttpStatusCode.Conflict, propioProhibido.StatusCode);

        using HttpResponseMessage ascenso = await entorno.EnviarConTokenAsync(
            HttpMethod.Post, $"/usuarios/{asistente.Id}/cambiar-rol", sesionPresidente.Token,
            new CambiarRolUsuarioRequest { Rol = "r_admin", PasswordActual = PasswordBase });
        Assert.Equal(HttpStatusCode.OK, ascenso.StatusCode);
        Assert.Equal(RolUsuario.Admin, asistente.Rol);
        Assert.Contains(await entorno.Unidad.Auditoria.ListarAsync(), registro => registro.Accion == "ROL_USUARIO_CAMBIADO"
            && (registro.DatosAntes ?? string.Empty).Contains("r_asistente", StringComparison.Ordinal)
            && (registro.DatosDespues ?? string.Empty).Contains("r_admin", StringComparison.Ordinal));

        using HttpResponseMessage sesionAnterior = await entorno.EnviarConTokenAsync(
            HttpMethod.Get, "/usuarios", sesionAsistente.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, sesionAnterior.StatusCode);
        LoginResponse? nuevaSesion = await entorno.LoginOkAsync(asistente.Username, PasswordBase);
        Assert.NotNull(nuevaSesion);
        Assert.True(nuevaSesion.DebeCambiarPassword);
        using HttpResponseMessage nuevosPermisos = await entorno.EnviarConTokenAsync(
            HttpMethod.Get, "/usuarios", nuevaSesion.Token);
        Assert.Equal(HttpStatusCode.Forbidden, nuevosPermisos.StatusCode);

        const string passwordNueva = "ClaveNuevaJerarquia2026!";
        using HttpResponseMessage cambioPassword = await entorno.EnviarConTokenAsync(
            HttpMethod.Post, "/auth/change-password", nuevaSesion.Token,
            new CambiarPasswordRequest { PasswordActual = PasswordBase, PasswordNueva = passwordNueva });
        Assert.Equal(HttpStatusCode.NoContent, cambioPassword.StatusCode);
        using HttpResponseMessage permisosTrasCambio = await entorno.EnviarConTokenAsync(
            HttpMethod.Get, "/usuarios", nuevaSesion.Token);
        Assert.Equal(HttpStatusCode.OK, permisosTrasCambio.StatusCode);

        using HttpResponseMessage degradacion = await entorno.EnviarConTokenAsync(
            HttpMethod.Post, $"/usuarios/{asistente.Id}/cambiar-rol", sesionPresidente.Token,
            new CambiarRolUsuarioRequest { Rol = "r_asistente", SoloLectura = true, PasswordActual = PasswordBase });
        Assert.Equal(HttpStatusCode.OK, degradacion.StatusCode);
        Assert.Equal(RolUsuario.Asistente, asistente.Rol);
        Assert.True(asistente.SoloLectura);
        using HttpResponseMessage sesionAdminRevocada = await entorno.EnviarConTokenAsync(
            HttpMethod.Get, "/usuarios", nuevaSesion.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, sesionAdminRevocada.StatusCode);
        LoginResponse? sesionDegradada = await entorno.LoginOkAsync(asistente.Username, passwordNueva);
        Assert.NotNull(sesionDegradada);
        using HttpResponseMessage adminDenegado = await entorno.EnviarConTokenAsync(
            HttpMethod.Get, "/usuarios", sesionDegradada.Token);
        Assert.Equal(HttpStatusCode.Forbidden, adminDenegado.StatusCode);
        using HttpResponseMessage escrituraDenegada = await entorno.EnviarConTokenAsync(
            HttpMethod.Post, "/api/protegido", sesionDegradada.Token);
        Assert.Equal(HttpStatusCode.Forbidden, escrituraDenegada.StatusCode);
    }

    [Fact]
    public async Task AsistentePuedeConsultarTrabajadoresPeroNoModificarlos()
    {
        await using var entorno = await EntornoAuthApi.CrearAsync();
        entorno.SembrarUsuario("asistente", RolUsuario.Asistente, PasswordBase);
        LoginResponse? login = await entorno.LoginOkAsync("asistente", PasswordBase);
        Assert.NotNull(login);

        using HttpResponseMessage lista = await entorno.EnviarConTokenAsync(
            HttpMethod.Get, "/trabajadores", login.Token);
        using HttpResponseMessage areas = await entorno.EnviarConTokenAsync(
            HttpMethod.Get, "/trabajadores/areas", login.Token);
        using HttpResponseMessage alta = await entorno.EnviarConTokenAsync(
            HttpMethod.Post,
            "/trabajadores",
            login.Token,
            new GuardarTrabajadorRequest
            {
                IdAreaTrabajo = 1,
                Identificacion = "1712345678",
                Nombres = "No autorizado",
                Contacto = "0990000000"
            });
        using HttpResponseMessage altaArea = await entorno.EnviarConTokenAsync(
            HttpMethod.Post,
            "/trabajadores/areas",
            login.Token,
            new GuardarAreaRequest { Nombre = "Limpieza" });

        Assert.Equal(HttpStatusCode.OK, lista.StatusCode);
        Assert.Equal(HttpStatusCode.OK, areas.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, alta.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, altaArea.StatusCode);
    }

    [Fact]
    public async Task AdministradorGestionaAreasYTrabajadores()
    {
        await using var entorno = await EntornoAuthApi.CrearAsync();
        entorno.SembrarUsuario("admin", RolUsuario.Admin, PasswordBase, esPresidente: true);
        LoginResponse? login = await entorno.LoginOkAsync("admin", PasswordBase);
        Assert.NotNull(login);

        using HttpResponseMessage altaArea = await entorno.EnviarConTokenAsync(
            HttpMethod.Post,
            "/trabajadores/areas",
            login.Token,
            new GuardarAreaRequest { Nombre = "Jardinería" });
        AreaTrabajoDto? area = await altaArea.Content.ReadFromJsonAsync<AreaTrabajoDto>(OpcionesJson);
        Assert.Equal(HttpStatusCode.Created, altaArea.StatusCode);
        Assert.NotNull(area);

        GuardarTrabajadorRequest solicitud = new()
        {
            IdAreaTrabajo = area.Id,
            Identificacion = " 1712345678 ",
            Nombres = "Juan Pérez",
            Contacto = "0991234567"
        };
        using HttpResponseMessage alta = await entorno.EnviarConTokenAsync(
            HttpMethod.Post, "/trabajadores", login.Token, solicitud);
        TrabajadorDto? creado = await alta.Content.ReadFromJsonAsync<TrabajadorDto>(OpcionesJson);
        Assert.Equal(HttpStatusCode.Created, alta.StatusCode);
        Assert.NotNull(creado);
        Assert.Equal("1712345678", creado.Identificacion);
        Assert.Equal("Jardinería", creado.AreaTrabajo);

        using HttpResponseMessage duplicado = await entorno.EnviarConTokenAsync(
            HttpMethod.Post, "/trabajadores", login.Token, solicitud);
        RespuestaError? errorDuplicado = await duplicado.Content.ReadFromJsonAsync<RespuestaError>(OpcionesJson);
        Assert.Equal(HttpStatusCode.Conflict, duplicado.StatusCode);
        Assert.Equal("duplicado", errorDuplicado?.Codigo);

        using HttpResponseMessage lista = await entorno.EnviarConTokenAsync(
            HttpMethod.Get,
            $"/trabajadores?buscar=juan&idArea={area.Id}&activo=true",
            login.Token);
        TrabajadorDto[]? resultado = await lista.Content.ReadFromJsonAsync<TrabajadorDto[]>(OpcionesJson);
        Assert.Equal(HttpStatusCode.OK, lista.StatusCode);
        Assert.Single(resultado!);

        using HttpResponseMessage edicion = await entorno.EnviarConTokenAsync(
            HttpMethod.Put,
            $"/trabajadores/{creado.Id}",
            login.Token,
            solicitud with { Activo = false });
        TrabajadorDto? desactivado = await edicion.Content.ReadFromJsonAsync<TrabajadorDto>(OpcionesJson);
        Assert.Equal(HttpStatusCode.OK, edicion.StatusCode);
        Assert.False(desactivado?.Activo);

        using HttpResponseMessage eliminarArea = await entorno.EnviarConTokenAsync(
            HttpMethod.Delete, $"/trabajadores/areas/{area.Id}", login.Token);
        Assert.Equal(HttpStatusCode.Conflict, eliminarArea.StatusCode);

        using HttpResponseMessage inexistente = await entorno.EnviarConTokenAsync(
            HttpMethod.Get, "/trabajadores/999", login.Token);
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
    }

    [Fact]
    public async Task RechazoDeAprobacionExigeMotivo()
    {
        await using var entorno = await EntornoAuthApi.CrearAsync();
        entorno.SembrarUsuario("admin", RolUsuario.Admin, PasswordBase);
        LoginResponse? login = await entorno.LoginOkAsync("admin", PasswordBase);
        Assert.NotNull(login);

        using HttpResponseMessage respuesta = await entorno.EnviarConTokenAsync(
            HttpMethod.Post,
            "/aprobaciones/bajas/1/rechazar",
            login.Token,
            new MotivoRechazoRequest { Motivo = "   " });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task SoloLecturaBloqueaEscrituraPeroPermiteConsultaCambioPasswordYLogout()
    {
        await using var entorno = await EntornoAuthApi.CrearAsync();
        entorno.SembrarUsuario("consulta", RolUsuario.Asistente, PasswordBase, soloLectura: true);
        LoginResponse? login = await entorno.LoginOkAsync("consulta", PasswordBase);
        Assert.NotNull(login);

        using HttpResponseMessage lectura = await entorno.EnviarConTokenAsync(
            HttpMethod.Get,
            "/api/protegido",
            login.Token);
        using HttpResponseMessage escritura = await entorno.EnviarConTokenAsync(
            HttpMethod.Post,
            "/api/protegido",
            login.Token);
        using HttpResponseMessage cambioPassword = await entorno.EnviarConTokenAsync(
            HttpMethod.Post,
            "/auth/change-password",
            login.Token,
            new CambiarPasswordRequest
            {
                PasswordActual = PasswordBase,
                PasswordNueva = "OtraClaveSegura2026!"
            });
        using HttpResponseMessage logout = await entorno.EnviarConTokenAsync(
            HttpMethod.Post,
            "/auth/logout",
            login.Token);

        Assert.Equal(HttpStatusCode.OK, lectura.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, escritura.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, cambioPassword.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
    }

    [Fact]
    public async Task PoliticaDeHoraLimiteSoloPermiteAlPresidenteConEscritura()
    {
        await using var entorno = await EntornoAuthApi.CrearAsync();
        entorno.SembrarUsuario("admin", RolUsuario.Admin, PasswordBase);
        entorno.SembrarUsuario("presidente", RolUsuario.Admin, PasswordBase, esPresidente: true);
        LoginResponse? adminLogin = await entorno.LoginOkAsync("admin", PasswordBase);
        LoginResponse? presidenteLogin = await entorno.LoginOkAsync("presidente", PasswordBase);
        Assert.NotNull(adminLogin);
        Assert.NotNull(presidenteLogin);

        using HttpResponseMessage admin = await entorno.EnviarConTokenAsync(
            HttpMethod.Post,
            "/api/hora-limite",
            adminLogin.Token);
        using HttpResponseMessage presidente = await entorno.EnviarConTokenAsync(
            HttpMethod.Post,
            "/api/hora-limite",
            presidenteLogin.Token);

        Assert.Equal(HttpStatusCode.Forbidden, admin.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, presidente.StatusCode);
    }

    [Fact]
    public async Task FuerzaBrutaBloqueaTemporalmenteYDesbloqueaAlVencerElPlazo()
    {
        await using var entorno = await EntornoAuthApi.CrearAsync(
            new AuthOptions { MaxIntentosFallidos = 3, MinutosBloqueo = 15 });
        entorno.SembrarUsuario("asistente.prueba", RolUsuario.Asistente, PasswordBase);

        for (int i = 0; i < 3; i++)
        {
            (HttpStatusCode estadoFallo, _) = await entorno.PostErrorAsync("/auth/login", new LoginRequest
            {
                Usuario = "asistente.prueba",
                Password = "Incorrecta!"
            });
            Assert.Equal(HttpStatusCode.Unauthorized, estadoFallo);
        }

        (HttpStatusCode estadoBloqueado, RespuestaError? errorBloqueado) = await entorno.PostErrorAsync(
            "/auth/login",
            new LoginRequest
            {
                Usuario = "asistente.prueba",
                Password = PasswordBase
            });
        Assert.Equal(HttpStatusCode.Locked, estadoBloqueado);
        Assert.Equal("cuenta_bloqueada", errorBloqueado?.Codigo);

        // Avanzar 16 minutos permite iniciar sesión nuevamente.
        entorno.Reloj.Avanzar(TimeSpan.FromMinutes(16));
        LoginResponse? login = await entorno.LoginOkAsync("asistente.prueba", PasswordBase);
        Assert.NotNull(login);
    }

    [Fact]
    public async Task ExpiracionPorInactividadYAbsolutaInvalidanTokenYPermitenNuevoLogin()
    {
        await using var entorno = await EntornoAuthApi.CrearAsync(
            new AuthOptions { TokenHoras = 8, InactividadMinutos = 30 });
        entorno.SembrarUsuario("admin.prueba", RolUsuario.Admin, PasswordBase);

        LoginResponse? login1 = await entorno.LoginOkAsync("admin.prueba", PasswordBase);
        Assert.NotNull(login1);

        // Expiración por inactividad (31 min).
        entorno.Reloj.Avanzar(TimeSpan.FromMinutes(31));
        using HttpResponseMessage meInactivo = await entorno.EnviarConTokenAsync(
            HttpMethod.Get,
            "/auth/me",
            login1.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, meInactivo.StatusCode);

        // Nuevo login cierra la sesión vencida y emite nuevo token.
        LoginResponse? login2 = await entorno.LoginOkAsync("admin.prueba", PasswordBase);
        Assert.NotNull(login2);

        // Un sondeo exitoso antes del límite no renueva la sesión.
        entorno.Reloj.Avanzar(TimeSpan.FromMinutes(20));
        using HttpResponseMessage sondeo = await entorno.EnviarConTokenAsync(HttpMethod.Get, "/auth/me", login2.Token);
        Assert.Equal(HttpStatusCode.OK, sondeo.StatusCode);
        entorno.Reloj.Avanzar(TimeSpan.FromMinutes(11));
        using HttpResponseMessage trasSondeo = await entorno.EnviarConTokenAsync(HttpMethod.Get, "/auth/me", login2.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, trasSondeo.StatusCode);

        LoginResponse? login3 = await entorno.LoginOkAsync("admin.prueba", PasswordBase);
        Assert.NotNull(login3);

        // Una consulta protegida de negocio sí cuenta como actividad. El límite absoluto permanece.
        for (int i = 0; i < 24; i++)
        {
            entorno.Reloj.Avanzar(TimeSpan.FromMinutes(20));
            using HttpResponseMessage consulta = await entorno.EnviarConTokenAsync(
                HttpMethod.Get, "/api/protegido", login3.Token);
            Assert.Equal(i < 23 ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, consulta.StatusCode);
        }
    }

    [Fact]
    public async Task RevocacionSoloAdminYInvalidacionInmediataDelToken()
    {
        await using var entorno = await EntornoAuthApi.CrearAsync();
        Usuario admin = entorno.SembrarUsuario("admin.jefe", RolUsuario.Admin, PasswordBase);
        Usuario asistente = entorno.SembrarUsuario("asistente.op", RolUsuario.Asistente, PasswordBase);

        LoginResponse? loginAdmin = await entorno.LoginOkAsync(admin.Username, PasswordBase);
        LoginResponse? loginAsistente = await entorno.LoginOkAsync(asistente.Username, PasswordBase);
        Assert.NotNull(loginAdmin);
        Assert.NotNull(loginAsistente);

        // El asistente no puede revocar sesiones (403 Forbidden).
        using HttpResponseMessage revocarAsistente = await entorno.EnviarConTokenAsync(
            HttpMethod.Post,
            $"/auth/usuarios/{admin.Id}/revocar",
            loginAsistente.Token);
        Assert.Equal(HttpStatusCode.Forbidden, revocarAsistente.StatusCode);

        // El administrador revoca la sesión del asistente (200 OK).
        using HttpResponseMessage revocarAdmin = await entorno.EnviarConTokenAsync(
            HttpMethod.Post,
            $"/auth/usuarios/{asistente.Id}/revocar",
            loginAdmin.Token);
        Assert.Equal(HttpStatusCode.OK, revocarAdmin.StatusCode);

        using JsonDocument doc = JsonDocument.Parse(await revocarAdmin.Content.ReadAsStringAsync());
        Assert.Equal(1, doc.RootElement.GetProperty("sesionesRevocadas").GetInt32());

        // El token revocado ya no es válido.
        using HttpResponseMessage meRevocado = await entorno.EnviarConTokenAsync(
            HttpMethod.Get,
            "/auth/me",
            loginAsistente.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, meRevocado.StatusCode);
    }

    [Fact]
    public async Task CambioObligatorioDePasswordDesbloqueaElAccesoALaApi()
    {
        await using var entorno = await EntornoAuthApi.CrearAsync();
        entorno.SembrarUsuario("temporal", RolUsuario.Asistente, PasswordBase, debeCambiarPassword: true);

        LoginResponse? login = await entorno.LoginOkAsync("temporal", PasswordBase);
        Assert.NotNull(login);
        Assert.True(login.DebeCambiarPassword);

        // Ruta general bloqueada mientras DebeCambiarPassword == true.
        using HttpResponseMessage bloqueado = await entorno.EnviarConTokenAsync(
            HttpMethod.Get,
            "/api/protegido",
            login.Token);
        Assert.Equal(HttpStatusCode.Forbidden, bloqueado.StatusCode);
        RespuestaError? errBloqueo = await bloqueado.Content.ReadFromJsonAsync<RespuestaError>(OpcionesJson);
        Assert.Equal("cambio_password_requerido", errBloqueo?.Codigo);

        // Rechaza reutilización y clave débil con 400.
        using HttpResponseMessage reutilizada = await entorno.EnviarConTokenAsync(
            HttpMethod.Post,
            "/auth/change-password",
            login.Token,
            new CambiarPasswordRequest
            {
                PasswordActual = PasswordBase,
                PasswordNueva = PasswordBase
            });
        Assert.Equal(HttpStatusCode.BadRequest, reutilizada.StatusCode);

        // Cambio válido devuelve 204 y habilita rutas protegidas.
        const string nuevaPassword = "NuevaClaveSegura2026!";
        using HttpResponseMessage cambioOk = await entorno.EnviarConTokenAsync(
            HttpMethod.Post,
            "/auth/change-password",
            login.Token,
            new CambiarPasswordRequest
            {
                PasswordActual = PasswordBase,
                PasswordNueva = nuevaPassword
            });
        Assert.Equal(HttpStatusCode.NoContent, cambioOk.StatusCode);

        using HttpResponseMessage permitido = await entorno.EnviarConTokenAsync(
            HttpMethod.Get,
            "/api/protegido",
            login.Token);
        Assert.Equal(HttpStatusCode.OK, permitido.StatusCode);
    }

    private sealed class EntornoAuthApi : IAsyncDisposable
    {
        private readonly WebApplication _app;
        private readonly HttpClient _cliente;
        private readonly UnidadDeTrabajoEnMemoria _unidad;
        private readonly IServicioPassword _passwords;
        private int _siguienteUsuarioId = 1;

        private EntornoAuthApi(
            WebApplication app,
            HttpClient cliente,
            UnidadDeTrabajoEnMemoria unidad,
            RelojControlado reloj,
            IServicioPassword passwords)
        {
            _app = app;
            _cliente = cliente;
            _unidad = unidad;
            Reloj = reloj;
            _passwords = passwords;
        }

        public RelojControlado Reloj { get; }

        public UnidadDeTrabajoEnMemoria Unidad => _unidad;

        public static async Task<EntornoAuthApi> CrearAsync(AuthOptions? opciones = null)
        {
            AuthOptions authOpciones = opciones ?? new AuthOptions();
            RelojControlado reloj = new(new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero));
            UnidadDeTrabajoEnMemoria unidad = new();

            WebApplicationBuilder builder = WebApplication.CreateBuilder(
                ["--urls=http://127.0.0.1:0"]);
            builder.Services.AddProblemDetails();
            builder.Services.AgregarAutenticacion(authOpciones);
            builder.Services.AddSingleton<TimeProvider>(reloj);
            builder.Services.AddSingleton(ZonaHorariaRerum.Desde("America/Guayaquil"));
            builder.Services.AddSingleton<IUnidadDeTrabajo>(unidad);
            builder.Services.AddScoped<IContextoAuditoria>(proveedor => proveedor.GetRequiredService<ContextoAuditoria>());
            builder.Services.AddScoped<ContextoAuditoria>();
            builder.Services.AddScoped<Rerum.Application.Respaldos.IRespaldosService>(
                _ => throw new InvalidOperationException("La ruta de restauración no debe resolver el servicio."));
            builder.Services.AddSingleton<IConsultaAuditoria, ConsultaAuditoriaPruebas>();
            builder.Services.AgregarAutenticacionWeb();
            builder.Services.AgregarAutorizacionRerum();
            builder.Services.AddSingleton<IIndicadoresService, IndicadoresVacios>();
            builder.Services.AddSingleton<IExportadorExcel, ExportadorExcelClosedXml>();
            builder.Services.AddSingleton(new RutasAlmacenamiento(Path.GetTempPath(), Path.GetTempPath(), Path.GetTempPath()));

            WebApplication app = builder.Build();
            app.UseAuthentication();
            app.UsarSoloLectura();
            MiddlewarePasswordObligatoria.UsarPasswordObligatoria(app);
            app.UseAuthorization();
            app.MapAutenticacionEndpoints();
            app.MapAprobacionesEndpoints();
            app.MapAuditoriaEndpoints();
            app.MapUsuariosEndpoints();
            app.MapTrabajadoresEndpoints();
            app.MapCatalogosInventarioEndpoints();
            app.MapProductosEndpoints();
            app.MapAdquisicionesEndpoints();
            app.MapMovimientosEndpoints();
            app.MapDocumentosOperacionesEndpoints();
            app.MapIndicadoresEndpoints();
            app.MapRespaldosEndpoints();
            app.MapGet("/api/protegido", static () => Results.Ok(new { ok = true }))
                .RequireAuthorization();
            app.MapPost("/api/protegido", static () => Results.Ok(new { ok = true }))
                .RequireAuthorization();
            app.MapPost("/api/solo-administrador", static () => Results.NoContent())
                .RequireAuthorization(PoliticasRerum.PuedeComprar);
            app.MapPost("/api/hora-limite", static () => Results.NoContent())
                .RequireAuthorization(PoliticasRerum.PuedeCambiarHoraLimite);

            await app.StartAsync();
            HttpClient cliente = new() { BaseAddress = new Uri(app.Urls.Single()) };
            IServicioPassword passwords = app.Services.GetRequiredService<IServicioPassword>();

            return new EntornoAuthApi(app, cliente, unidad, reloj, passwords);
        }

        public Usuario SembrarUsuario(
            string username,
            RolUsuario rol,
            string password,
            bool activo = true,
            bool debeCambiarPassword = false,
            bool soloLectura = false,
            bool esPresidente = false)
        {
            int id = _siguienteUsuarioId++;
            Usuario usuario = new()
            {
                Id = id,
                Cedula = $"01020304{id:00}",
                Nombres = $"Usuario {username}",
                Telefono = "0999999999",
                Cargo = rol == RolUsuario.Admin ? "Administrador" : "Asistente",
                Rol = rol,
                Username = username,
                PasswordHash = _passwords.Generar(password),
                Activo = activo,
                DebeCambiarPassword = debeCambiarPassword,
                SoloLectura = soloLectura,
                EsPresidente = esPresidente
            };
            _unidad.Usuarios.Sembrar(usuario);
            return usuario;
        }

        public async Task<LoginResponse?> LoginOkAsync(string usuario, string password)
        {
            using HttpResponseMessage respuesta = await _cliente.PostAsJsonAsync(
                "/auth/login",
                new LoginRequest { Usuario = usuario, Password = password },
                OpcionesJson);
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
            return await respuesta.Content.ReadFromJsonAsync<LoginResponse>(OpcionesJson);
        }

        public async Task<(HttpStatusCode Estado, RespuestaError? Error)> PostErrorAsync<T>(
            string ruta,
            T cuerpo)
        {
            using HttpResponseMessage respuesta = await _cliente.PostAsJsonAsync(ruta, cuerpo, OpcionesJson);
            RespuestaError? error = await respuesta.Content.ReadFromJsonAsync<RespuestaError>(OpcionesJson);
            return (respuesta.StatusCode, error);
        }

        public async Task<HttpResponseMessage> EnviarConTokenAsync(
            HttpMethod metodo,
            string ruta,
            string token,
            object? cuerpo = null)
        {
            using HttpRequestMessage peticion = new(metodo, ruta);
            peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (cuerpo is not null)
            {
                peticion.Content = JsonContent.Create(cuerpo, options: OpcionesJson);
            }

            return await _cliente.SendAsync(peticion).ConfigureAwait(false);
        }

        public async ValueTask DisposeAsync()
        {
            _cliente.Dispose();
            await _app.StopAsync();
            await _app.DisposeAsync();
        }
    }

    private sealed class IndicadoresVacios : IIndicadoresService
    {
        public Task<IndicadoresResumen> ObtenerResumenAsync(DateOnly desde, DateOnly hasta, CancellationToken cancellationToken = default)
            => Task.FromResult(new IndicadoresResumen(desde, hasta, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0));

        public Task<InicioIndicadores> ObtenerInicioAsync(DateOnly desde, DateOnly hasta, int idUsuario, bool administrador,
            int? limiteAlertas = 8, CancellationToken cancellationToken = default)
            => Task.FromResult(new InicioIndicadores(desde, hasta, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
                Enumerable.Range(0, hasta.DayNumber - desde.DayNumber + 1)
                    .Select(offset => new PuntoActividad(desde.AddDays(offset), 0, 0)).ToArray(),
                [], [], [], []));

        public Task<ReportesIndicadores> ObtenerReportesAsync(DateOnly desde, DateOnly hasta, CancellationToken cancellationToken = default)
            => Task.FromResult(new ReportesIndicadores(desde, hasta, [], [], [], [], [], [], [], [], [], []));
    }

    private sealed class RelojControlado(DateTimeOffset inicial) : TimeProvider
    {
        private DateTimeOffset _ahora = inicial;

        public void Avanzar(TimeSpan incremento) => _ahora = _ahora.Add(incremento);

        public override DateTimeOffset GetUtcNow() => _ahora;
    }

    private sealed class UnidadDeTrabajoEnMemoria : IUnidadDeTrabajo
    {
        public UnidadDeTrabajoEnMemoria()
        {
            Sesiones = new SesionesMemoria(Usuarios);
        }

        public UsuariosMemoria Usuarios { get; } = new();

        public SesionesMemoria Sesiones { get; }

        public AuditoriaMemoria Auditoria { get; } = new();

        IUsuarioRepositorio IUnidadDeTrabajo.Usuarios => Usuarios;

        ISesionRepositorio IUnidadDeTrabajo.Sesiones => Sesiones;

        IAuditoriaRepositorio IUnidadDeTrabajo.Auditoria => Auditoria;

        public IConfiguracionRepositorio Configuracion => throw new NotSupportedException();

        public IProductoRepositorio Productos => throw new NotSupportedException();

        public ICategoriaAreaRepositorio CategoriasArea => throw new NotSupportedException();

        public IProveedorRepositorio Proveedores => throw new NotSupportedException();

        public TrabajadoresMemoria Trabajadores { get; } = new();

        ITrabajadorRepositorio IUnidadDeTrabajo.Trabajadores => Trabajadores;

        public ICompraRepositorio Compras => throw new NotSupportedException();

        public IMovimientoRepositorio Movimientos => throw new NotSupportedException();

        public IPrestamoRepositorio Prestamos => throw new NotSupportedException();

        public IBajaRepositorio Bajas => throw new NotSupportedException();

        public IDocumentoRepositorio Documentos => throw new NotSupportedException();

        public IRespaldoRepositorio Respaldos => throw new NotSupportedException();

        public IImportacionRepositorio Importaciones => throw new NotSupportedException();

        public IMedidaRepositorio Medidas { get; } = new MedidasMemoria();

        public ITallaRepositorio Tallas => throw new NotSupportedException();

        public IEstadoPrestamoRepositorio EstadosPrestamo => throw new NotSupportedException();

        public IAreaProveedorRepositorio AreasProveedor => throw new NotSupportedException();

        public AreasTrabajoMemoria AreasTrabajo { get; } = new();

        IAreaTrabajoRepositorio IUnidadDeTrabajo.AreasTrabajo => AreasTrabajo;

        public Task<int> GuardarCambiosAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(0);

        public Task IniciarTransaccionAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task BloquearOperacionAsync(
            string tipo,
            int idSolicitud,
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task BloquearGestionUsuariosAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task ConfirmarTransaccionAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task RevertirTransaccionAsync(CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class TrabajadoresMemoria : ITrabajadorRepositorio
    {
        private readonly List<Trabajador> _elementos = [];

        public Task<Trabajador?> ObtenerPorIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult(_elementos.FirstOrDefault(trabajador => trabajador.Id == id));

        public Task<IReadOnlyList<Trabajador>> ListarAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Trabajador>>(_elementos.ToArray());

        public Task AgregarAsync(Trabajador entidad, CancellationToken cancellationToken = default)
        {
            entidad.Id = _elementos.Count == 0 ? 1 : _elementos.Max(trabajador => trabajador.Id) + 1;
            _elementos.Add(entidad);
            return Task.CompletedTask;
        }

        public void Actualizar(Trabajador entidad)
        {
        }

        public void Eliminar(Trabajador entidad) => _elementos.Remove(entidad);

        public IQueryable<Trabajador> Consultar() => _elementos.AsQueryable();

        public Task<bool> ExisteIdentificacionAsync(
            string identificacion,
            CancellationToken cancellationToken = default)
            => Task.FromResult(_elementos.Any(trabajador => trabajador.Identificacion == identificacion));
    }

    private sealed class AreasTrabajoMemoria : IAreaTrabajoRepositorio
    {
        private readonly List<AreaTrabajo> _elementos = [];

        public Task<AreaTrabajo?> ObtenerPorIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult(_elementos.FirstOrDefault(area => area.Id == id));

        public Task<IReadOnlyList<AreaTrabajo>> ListarAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<AreaTrabajo>>(_elementos.ToArray());

        public Task AgregarAsync(AreaTrabajo entidad, CancellationToken cancellationToken = default)
        {
            entidad.Id = _elementos.Count == 0 ? 1 : _elementos.Max(area => area.Id) + 1;
            _elementos.Add(entidad);
            return Task.CompletedTask;
        }

        public void Actualizar(AreaTrabajo entidad)
        {
        }

        public void Eliminar(AreaTrabajo entidad) => _elementos.Remove(entidad);

        public IQueryable<AreaTrabajo> Consultar() => _elementos.AsQueryable();
    }

    private sealed class UsuariosMemoria : IUsuarioRepositorio
    {
        private readonly List<Usuario> _elementos = [];

        public void Sembrar(Usuario usuario) => _elementos.Add(usuario);

        public Task<Usuario?> ObtenerPorIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult(_elementos.FirstOrDefault(u => u.Id == id));

        public Task<IReadOnlyList<Usuario>> ListarAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Usuario>>(_elementos);

        public Task AgregarAsync(Usuario entidad, CancellationToken cancellationToken = default)
        {
            if (entidad.Id <= 0)
            {
                entidad.Id = _elementos.Select(usuario => usuario.Id).DefaultIfEmpty().Max() + 1;
            }

            _elementos.Add(entidad);
            return Task.CompletedTask;
        }

        public void Actualizar(Usuario entidad)
        {
        }

        public void Eliminar(Usuario entidad) => _elementos.Remove(entidad);

        public IQueryable<Usuario> Consultar() => _elementos.AsQueryable();

        public Task<Usuario?> ObtenerPorNombreUsuarioAsync(
            string nombreUsuario,
            CancellationToken cancellationToken = default)
            => Task.FromResult(_elementos.FirstOrDefault(u => u.Username == nombreUsuario));

        public Task<bool> ExisteNombreUsuarioAsync(
            string nombreUsuario,
            CancellationToken cancellationToken = default)
            => Task.FromResult(_elementos.Any(u => u.Username == nombreUsuario));

        public Task<Usuario?> ObtenerPresidenteAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(_elementos.FirstOrDefault(u => u.EsPresidente));
    }

    private sealed class SesionesMemoria(UsuariosMemoria usuarios) : ISesionRepositorio
    {
        private readonly List<SesionUsuario> _elementos = [];

        public Task<SesionUsuario?> ObtenerPorIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(_elementos.FirstOrDefault(s => s.Id == id));

        public Task<IReadOnlyList<SesionUsuario>> ListarAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<SesionUsuario>>(_elementos);

        public Task AgregarAsync(SesionUsuario entidad, CancellationToken cancellationToken = default)
        {
            if (entidad.Id == Guid.Empty)
            {
                entidad.Id = Guid.NewGuid();
            }

            _elementos.Add(entidad);
            return Task.CompletedTask;
        }

        public void Actualizar(SesionUsuario entidad)
        {
        }

        public void Eliminar(SesionUsuario entidad) => _elementos.Remove(entidad);

        public IQueryable<SesionUsuario> Consultar() => _elementos.AsQueryable();

        public Task<SesionUsuario?> ObtenerActivaPorUsuarioAsync(
            int idUsuario,
            CancellationToken cancellationToken = default)
            => Task.FromResult(_elementos.FirstOrDefault(
                s => s.IdUsuario == idUsuario && s.Estado == EstadoSesion.Activa));

        public async Task<SesionUsuario?> ObtenerPorTokenHashAsync(
            string tokenHash,
            CancellationToken cancellationToken = default)
        {
            SesionUsuario? sesion = _elementos.FirstOrDefault(s => s.TokenHash == tokenHash);
            if (sesion is not null && sesion.Usuario is null)
            {
                sesion.Usuario = await usuarios
                    .ObtenerPorIdAsync(sesion.IdUsuario, cancellationToken)
                    .ConfigureAwait(false);
            }

            return sesion;
        }

        public async Task<bool> RegistrarActividadActivaAsync(Guid id, DateTimeOffset ahora,
            DateTimeOffset limiteAbsoluto, DateTimeOffset limiteInactividad, CancellationToken cancellationToken = default)
        {
            var sesion = await ObtenerPorIdAsync(id, cancellationToken);
            if (sesion is not { EstaActiva: true } || sesion.FechaInicio <= limiteAbsoluto
                || sesion.UltimaActividad <= limiteInactividad)
            {
                return false;
            }

            if (sesion.UltimaActividad < ahora)
            {
                sesion.RegistrarActividad(ahora);
            }

            return true;
        }

        public async Task<bool> CerrarActivaAsync(Guid id, int idUsuario, DateTimeOffset ahora,
            CancellationToken cancellationToken = default)
        {
            var sesion = await ObtenerPorIdAsync(id, cancellationToken);
            if (sesion is not { EstaActiva: true } || sesion.IdUsuario != idUsuario)
            {
                return false;
            }

            sesion.Cerrar(ahora);
            return true;
        }

        public Task<int> RevocarActivasAsync(
            int idUsuario,
            DateTimeOffset fecha,
            CancellationToken cancellationToken = default)
        {
            List<SesionUsuario> activas = _elementos
                .Where(s => s.IdUsuario == idUsuario && s.Estado == EstadoSesion.Activa)
                .ToList();

            foreach (SesionUsuario sesion in activas)
            {
                sesion.Cerrar(fecha, revocada: true);
            }

            return Task.FromResult(activas.Count);
        }
    }

    private sealed class AuditoriaMemoria : IAuditoriaRepositorio
    {
        private readonly List<Auditoria> _elementos = [];

        public Task<Auditoria?> ObtenerPorIdAsync(long id, CancellationToken cancellationToken = default)
            => Task.FromResult(_elementos.FirstOrDefault(a => a.Id == id));

        public Task<IReadOnlyList<Auditoria>> ListarAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Auditoria>>(_elementos);

        public Task AgregarAsync(Auditoria entidad, CancellationToken cancellationToken = default)
        {
            _elementos.Add(entidad);
            return Task.CompletedTask;
        }

        public void Actualizar(Auditoria entidad)
        {
        }

        public void Eliminar(Auditoria entidad) => _elementos.Remove(entidad);

        public IQueryable<Auditoria> Consultar() => _elementos.AsQueryable();

        public Task<IReadOnlyList<Auditoria>> ListarPorEntidadAsync(
            string entidad,
            string idEntidad,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Auditoria>>(
                _elementos.Where(a => a.Entidad == entidad && a.IdEntidad == idEntidad).ToList());
    }
}
