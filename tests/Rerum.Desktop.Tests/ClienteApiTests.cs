using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Modules.Autenticacion.ViewModels;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;
using Rerum.Desktop.ViewModels;

namespace Rerum.Desktop.Tests;

public sealed class ClienteApiTests
{
    private const string Salud = """{"status":"ok","checks":{}}""";
    private const string Lista = """{"status":"ok","checks":{"postgresql":"Healthy"}}""";
    private const string SinPostgres = """{"status":"error","checks":{"postgresql":"Unhealthy"}}""";

    [Fact]
    public async Task LimpiarAuditoriaBorraSeleccionYFiltrosYVuelveALaPrimeraPagina()
    {
        var destinos = new List<Uri>();
        using var cliente = CrearCliente((solicitud, _) =>
        {
            var url = solicitud.RequestUri!;
            destinos.Add(url);
            bool segunda = url.Query.Contains("pagina=2", StringComparison.Ordinal);
            return Task.FromResult(url.AbsolutePath.EndsWith("/1", StringComparison.Ordinal)
                ? Respuesta(HttpStatusCode.OK, """{"antes":"{\"activo\":true}","despues":"{\"activo\":false}"}""")
                : Respuesta(HttpStatusCode.OK, segunda
                    ? """{"pagina":2,"tamanoPagina":1,"total":2,"elementos":[{"id":1,"accion":"LOGIN","entidad":"ADMINISTRACION"}]}"""
                    : """{"pagina":1,"tamanoPagina":1,"total":2,"elementos":[{"id":1,"accion":"LOGIN","entidad":"ADMINISTRACION"}]}"""));
        });
        var almacen = new AlmacenSesionEnMemoria();
        almacen.Establecer("token-sintetico", new UsuarioDto { Rol = "r_admin", Activo = true }, Destino().DireccionBase);
        var gestor = new GestorSesionCliente(new ClienteAutenticacionApi(cliente), almacen);
        using var vm = new AuditoriaViewModel(cliente, almacen, gestor) { Accion = "Login", UsuarioActor = "admin.prueba" };
        await vm.ActivarAsync();
        await ((Rerum.Desktop.Comun.ComandoAsincrono)vm.Siguiente).EjecutarAsync();
        Assert.Equal("Página 2 de 2", vm.Paginas);
        vm.Seleccion = Assert.Single(vm.Registros);
        await ((Rerum.Desktop.Comun.ComandoAsincrono)vm.VerDetalle).EjecutarAsync();
        Assert.NotNull(vm.Detalle);

        await ((Rerum.Desktop.Comun.ComandoAsincrono)vm.Limpiar).EjecutarAsync();

        Assert.Equal("Página 1 de 2", vm.Paginas);
        Assert.Null(vm.Seleccion);
        Assert.Null(vm.Detalle);
        Assert.Empty(vm.Accion);
        Assert.Empty(vm.UsuarioActor);
        Assert.Equal("?pagina=1", destinos[^1].Query);
    }

    [Fact]
    public async Task SalirDeAuditoriaCancelaYDescartaLaRespuestaYElCierreLimpiaLaSesion()
    {
        var iniciada = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var liberar = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int llamadas = 0;
        using var cliente = CrearCliente(async (_, token) =>
        {
            if (++llamadas == 1)
            {
                iniciada.SetResult(token);
                await liberar.Task;
            }

            return Respuesta(HttpStatusCode.OK,
                """{"pagina":1,"tamanoPagina":20,"total":1,"elementos":[{"id":1,"accion":"LOGIN","entidad":"ADMINISTRACION"}]}""");
        });
        var almacen = new AlmacenSesionEnMemoria();
        almacen.Establecer("token-sintetico", new UsuarioDto { Rol = "r_admin", Activo = true }, Destino().DireccionBase);
        var gestor = new GestorSesionCliente(new ClienteAutenticacionApi(cliente), almacen);
        using var vm = new AuditoriaViewModel(cliente, almacen, gestor);
        Task consulta = vm.ActivarAsync();
        var pendiente = await iniciada.Task.WaitAsync(TimeSpan.FromSeconds(5));
        vm.Desactivar();
        Assert.True(pendiente.IsCancellationRequested);
        Assert.False(vm.Buscar.CanExecute(null));
        liberar.SetResult();
        await consulta;
        Assert.Empty(vm.Registros);

        await vm.ActivarAsync();
        vm.Seleccion = Assert.Single(vm.Registros);
        gestor.ManejarNoAutenticado();
        Assert.Empty(vm.Registros);
        Assert.Null(vm.Seleccion);
        Assert.Null(vm.Detalle);
        await vm.ActivarAsync();
        Assert.Equal(2, llamadas);
    }

    [Fact]
    public async Task ErrorHttpConservaCodigoCamposYCorrelacion()
    {
        using var cliente = CrearCliente((_, _) => Task.FromResult(Respuesta(HttpStatusCode.BadRequest,
            """{"estado":400,"codigo":"datos_invalidos","mensaje":"Revisa el actor.","traza":"solicitud-1","errores":{"actor":["Indica un entero."]}}""")));
        var resultado = await cliente.EnviarAsync<object>(Destino(), HttpMethod.Get, "/auditoria?actor=invalido");
        Assert.Equal(EstadoRespuestaApi.ErrorHttp, resultado.Estado);
        Assert.Equal(HttpStatusCode.BadRequest, resultado.CodigoHttp);
        Assert.Equal("Revisa el actor.", resultado.Mensaje);
        Assert.Equal("datos_invalidos", resultado.Error?.Codigo);
        Assert.Equal("solicitud-1", resultado.Error?.Traza);
        Assert.Equal("Indica un entero.", Assert.Single(resultado.Error!.Errores["actor"]));
    }

    [Fact]
    public async Task SerializaUnaSolicitudYDeserializaUnContratoExistente()
    {
        using var cliente = CrearCliente(async (solicitud, ct) =>
        {
            Assert.Equal(HttpMethod.Post, solicitud.Method);
            Assert.Equal("https://inventario.local/api/prueba", solicitud.RequestUri?.AbsoluteUri);
            Assert.Equal("Bearer", solicitud.Headers.Authorization?.Scheme);
            using JsonDocument json = JsonDocument.Parse(await solicitud.Content!.ReadAsStringAsync(ct));
            Assert.Equal("ABC", json.RootElement.GetProperty("clave").GetString());
            return Respuesta(HttpStatusCode.OK, """{"clave":"DEF","valor":"17:30"}""");
        });

        var respuesta = await cliente.EnviarAsync<ConfiguracionDto>(Destino(), HttpMethod.Post, "/api/prueba",
            new { Clave = "ABC" }, new AuthenticationHeaderValue("Bearer", "valor-sintetico"));

        Assert.Equal(EstadoRespuestaApi.Correcta, respuesta.Estado);
        Assert.Equal("DEF", respuesta.Datos?.Clave);
        Assert.Equal("17:30", respuesta.Datos?.Valor);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, Lista, nameof(EstadoConexion.Disponible))]
    [InlineData(HttpStatusCode.ServiceUnavailable, SinPostgres, nameof(EstadoConexion.SoloApi))]
    [InlineData(HttpStatusCode.OK, Salud, nameof(EstadoConexion.RespuestaInvalida))]
    [InlineData(HttpStatusCode.ServiceUnavailable, "{", nameof(EstadoConexion.RespuestaInvalida))]
    [InlineData(HttpStatusCode.ServiceUnavailable, Salud, nameof(EstadoConexion.Inaccesible))]
    public async Task InterpretaLaDisponibilidad(HttpStatusCode codigo, string contenido, string esperado)
    {
        using var cliente = CrearCliente((solicitud, _) =>
        {
            Assert.Null(solicitud.Headers.Authorization);
            return Task.FromResult(solicitud.RequestUri?.AbsolutePath == "/health"
                ? Respuesta(HttpStatusCode.OK, Salud)
                : Respuesta(codigo, contenido));
        });

        Assert.Equal(esperado, (await new ComprobadorConexion(cliente).ProbarAsync(Destino())).ToString());
    }

    [Theory]
    [InlineData(HttpRequestError.ConnectionError, nameof(EstadoConexion.Inaccesible))]
    [InlineData(HttpRequestError.SecureConnectionError, nameof(EstadoConexion.IdentidadNoConfiable))]
    public async Task ClasificaErroresDeTransporte(HttpRequestError error, string esperado)
    {
        using var cliente = CrearCliente((_, _) => throw new HttpRequestException(error, "detalle interno sintético"));

        Assert.Equal(esperado, (await new ComprobadorConexion(cliente).ProbarAsync(Destino())).ToString());
    }

    [Fact]
    public async Task Un503NoReintentaLaEscrituraNiRevelaDetalles()
    {
        int intentos = 0;
        using var cliente = CrearCliente((_, _) =>
        {
            intentos++;
            return Task.FromResult(Respuesta(HttpStatusCode.ServiceUnavailable, """{"detail":"detalle interno sintético"}"""));
        });

        var resultado = await cliente.EnviarAsync<ConfiguracionDto>(Destino(), HttpMethod.Post, "/api/prueba", new { Valor = 1 });

        Assert.Equal(1, intentos);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, resultado.CodigoHttp);
        Assert.Equal(EstadoRespuestaApi.ErrorHttp, resultado.Estado);
        Assert.Null(resultado.Datos);
        Assert.DoesNotContain("detalle", resultado.Mensaje, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("{", "application/json")]
    [InlineData("null", "application/json")]
    [InlineData("<html>Error</html>", "text/html")]
    public async Task RechazaRespuestasInvalidas(string cuerpo, string tipo)
    {
        using var cliente = CrearCliente((_, _) => Task.FromResult(Respuesta(HttpStatusCode.OK, cuerpo, tipo)));

        var resultado = await cliente.EnviarAsync<ConfiguracionDto>(Destino(), HttpMethod.Get, "/api/prueba");

        Assert.Equal(EstadoRespuestaApi.RespuestaInvalida, resultado.Estado);
        Assert.Null(resultado.Datos);
    }

    [Fact]
    public async Task AceptaRespuestaSinContenido()
    {
        using var cliente = CrearCliente((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent)));

        var resultado = await cliente.EnviarAsync<ConfiguracionDto>(Destino(), HttpMethod.Post, "/api/prueba");

        Assert.Equal(EstadoRespuestaApi.Correcta, resultado.Estado);
        Assert.Equal(HttpStatusCode.NoContent, resultado.CodigoHttp);
        Assert.Null(resultado.Datos);
    }

    [Fact]
    public async Task DistingueTiempoAgotadoDeCancelacion()
    {
        using var cliente = CrearCliente(EsperarHastaCancelar, TimeSpan.FromMilliseconds(100));
        var agotado = await cliente.EnviarAsync<ConfiguracionDto>(Destino(), HttpMethod.Get, "/api/prueba");
        Assert.Equal(EstadoRespuestaApi.TiempoAgotado, agotado.Estado);

        using var cancelacion = new CancellationTokenSource();
        var inicio = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancelable = CrearCliente(async (solicitud, ct) =>
        {
            inicio.SetResult();
            return await EsperarHastaCancelar(solicitud, ct);
        });
        Task<ResultadoApi<ConfiguracionDto>> tarea = cancelable.EnviarAsync<ConfiguracionDto>(
            Destino(), HttpMethod.Get, "/api/prueba", cancellationToken: cancelacion.Token);
        await inicio.Task;
        await cancelacion.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => tarea);
    }

    [Theory]
    [InlineData("https://ajeno.local/api/prueba")]
    [InlineData("//ajeno.local/api/prueba")]
    [InlineData("/\\ajeno.local/api/prueba")]
    [InlineData("/api/prueba#fragmento")]
    public async Task NoEnviaSolicitudesAUnDestinoInvalido(string ruta)
    {
        using var cliente = CrearCliente((_, _) => throw new InvalidOperationException("No debe usar el transporte."));

        var resultado = await cliente.EnviarAsync<ConfiguracionDto>(Destino(), HttpMethod.Get, ruta);

        Assert.Equal(EstadoRespuestaApi.ConfiguracionInvalida, resultado.Estado);
    }

    [Fact]
    public async Task TrataLaRedireccionComoErrorSinReintento()
    {
        using var cliente = CrearCliente((solicitud, _) =>
        {
            Assert.Equal("inventario.local", solicitud.RequestUri?.Host);
            var respuesta = new HttpResponseMessage(HttpStatusCode.Redirect);
            respuesta.Headers.Location = new Uri("https://ajeno.local/api/prueba");
            return Task.FromResult(respuesta);
        });

        var resultado = await cliente.EnviarAsync<ConfiguracionDto>(Destino(), HttpMethod.Get, "/api/prueba");

        Assert.Equal(HttpStatusCode.Redirect, resultado.CodigoHttp);
        Assert.Equal(EstadoRespuestaApi.ErrorHttp, resultado.Estado);
    }

    [Fact]
    public async Task HttpSoloSeAdmiteEnDebugYParaComprobacionesDeSalud()
    {
        bool valido = ConfiguracionServidor.IntentarCrear("localhost", 5246, "http", out var configuracion);
#if DEBUG
        Assert.True(valido);
        Assert.NotNull(configuracion);
        using var cliente = CrearCliente((solicitud, _) =>
        {
            Assert.Equal(HttpMethod.Get, solicitud.Method);
            Assert.Equal("/health", solicitud.RequestUri?.AbsolutePath);
            Assert.Null(solicitud.Content);
            Assert.Null(solicitud.Headers.Authorization);
            return Task.FromResult(Respuesta(HttpStatusCode.OK, Salud));
        });

        var salud = await cliente.ConsultarSaludAsync(configuracion, false, CancellationToken.None);
        Assert.Equal(EstadoRespuestaApi.Correcta, salud.Estado);
        var rechazo = await cliente.EnviarAsync<ConfiguracionDto>(configuracion, HttpMethod.Post, "/health",
            new { Valor = 1 }, new AuthenticationHeaderValue("Bearer", "valor-sintetico"));
        Assert.Equal(EstadoRespuestaApi.ConfiguracionInvalida, rechazo.Estado);
#else
        await Task.CompletedTask;
        Assert.False(valido);
        Assert.Null(configuracion);
#endif
    }

    [Fact]
    public async Task ProbarOtroServidorSinGuardarloConservaElDestinoDeLaSesion()
    {
        var ruta = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rerum-destino-{Guid.NewGuid():N}.json");
        var almacen = new AlmacenConfiguracionServidor(ruta);
        var original = Destino();
        await almacen.GuardarAsync(original, CancellationToken.None);
        try
        {
            using var cliente = CrearCliente((solicitud, _) =>
            {
                Assert.Equal("otro.local", solicitud.RequestUri?.Host);
                Assert.Null(solicitud.Headers.Authorization);
                return Task.FromResult(Respuesta(HttpStatusCode.OK, Salud));
            });
            var conexion = new ConexionViewModel(almacen, new ComprobadorConexion(cliente));
            await conexion.InicializarAsync();
            var tokenDestino = conexion.ObtenerTokenDestino(original.DireccionBase);
            int cambios = 0;
            conexion.DestinoCambiado += (_, _) => cambios++;
            Assert.True(ConfiguracionServidor.IntentarCrear("otro.local", 443, "https", out var candidato));

            await conexion.ProbarAsync(candidato, CancellationToken.None);

            Assert.Equal(0, cambios);
            Assert.False(tokenDestino.IsCancellationRequested);
            Assert.Equal(original, conexion.Configuracion);
            Assert.Equal(original, await almacen.CargarAsync());
            conexion.Cancelar();
        }
        finally
        {
            System.IO.File.Delete(ruta);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CambiarDestinoCierraSesionSoloEnElOrigenYEsperaAntesDeGuardar(bool origenDisponible)
    {
        var ruta = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rerum-destino-{Guid.NewGuid():N}.json");
        var configuraciones = new AlmacenConfiguracionServidor(ruta);
        var original = Destino();
        await configuraciones.GuardarAsync(original);
        var solicitudLogout = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var responderLogout = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int cierres = 0;
        using var transporte = CrearCliente(async (solicitud, ct) =>
        {
            if (solicitud.RequestUri!.AbsolutePath == "/auth/logout")
            {
                Assert.Equal(original.DireccionBase.Authority, solicitud.RequestUri.Authority);
                Assert.Equal("token-sintetico", solicitud.Headers.Authorization?.Parameter);
                cierres++;
                solicitudLogout.TrySetResult();
                await responderLogout.Task.WaitAsync(ct);
                return new HttpResponseMessage(origenDisponible ? HttpStatusCode.NoContent : HttpStatusCode.ServiceUnavailable);
            }

            Assert.Null(solicitud.Headers.Authorization);
            if (solicitud.RequestUri.AbsolutePath == "/auth/login")
            {
                Assert.Equal(original.DireccionBase.Authority, solicitud.RequestUri.Authority);
                return origenDisponible
                    ? Respuesta(HttpStatusCode.OK, """{"token":"token-nuevo","usuario":{"usuario":"sintetico"}}""")
                    : new HttpResponseMessage(HttpStatusCode.Conflict);
            }

            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        });
        var conexion = new ConexionViewModel(configuraciones, new ComprobadorConexion(transporte));
        try
        {
            await conexion.InicializarAsync();
            var tokenDestino = conexion.ObtenerTokenDestino(original.DireccionBase);
            var almacen = new AlmacenSesionEnMemoria();
            almacen.Establecer("token-sintetico", new UsuarioDto { Usuario = "sintetico" }, original.DireccionBase);
            var autenticacion = new ClienteAutenticacionApi(transporte, conexion.ObtenerTokenDestino);
            var gestor = new GestorSesionCliente(autenticacion, almacen);
            using var sesion = new MainWindowViewModel(almacen, gestor);
            var salidas = new List<SesionFinalizadaEventArgs>();
            sesion.SesionFinalizada += (_, salida) => salidas.Add(salida);
            bool aceptar = false;
            int confirmaciones = 0;
            var dialogo = new ConfiguracionConexionViewModel(conexion, (mensaje, noDisponible) =>
            {
                Assert.True(noDisponible);
                Assert.Contains("cerrará tu sesión local", mensaje);
                confirmaciones++;
                return aceptar;
            }, sesion.CambiarServidorAsync);

            await dialogo.EjecutarAsync(guardar: true);
            Assert.True(almacen.EstaAutenticado);
            Assert.Equal(0, confirmaciones);

            dialogo.Servidor = "otro.local";
            await dialogo.EjecutarAsync(guardar: false);
            Assert.True(almacen.EstaAutenticado);
            Assert.Equal(0, cierres);
            await dialogo.EjecutarAsync(guardar: true);
            Assert.True(almacen.EstaAutenticado);
            Assert.Equal(original, await configuraciones.CargarAsync());
            Assert.Equal(0, cierres);

            aceptar = true;
            Task cambio = dialogo.EjecutarAsync(guardar: true);
            await solicitudLogout.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await dialogo.EjecutarAsync(guardar: true);
            await sesion.CerrarSesionAsync();
            dialogo.Cancelar();
            Assert.Empty(salidas);
            Assert.False(tokenDestino.IsCancellationRequested);
            Assert.Equal(original, await configuraciones.CargarAsync());
            responderLogout.SetResult();
            await cambio.WaitAsync(TimeSpan.FromSeconds(5));

            Assert.Equal(1, cierres);
            Assert.Equal(2, confirmaciones);
            Assert.Null(almacen.Token);
            Assert.Null(almacen.UsuarioActual);
            Assert.True(tokenDestino.IsCancellationRequested);
            Assert.Equal("otro.local", (await configuraciones.CargarAsync())?.DireccionBase.Host);
            string? aviso = Assert.Single(salidas).Mensaje;
            Assert.Contains("El servidor cambió", aviso);
            Assert.Equal(!origenDisponible, aviso!.Contains("no confirmó", StringComparison.Ordinal));

            var restaurar = new ConfiguracionConexionViewModel(conexion, (_, _) => false)
            {
                Servidor = original.DireccionBase.Host
            };
            await restaurar.EjecutarAsync(guardar: true);
            var credenciales = new LoginRequest { Usuario = "sintetico", Password = "solo-pruebas" };
            if (origenDisponible)
            {
                var login = await autenticacion.IniciarSesionAsync(original.DireccionBase, credenciales);
                Assert.Equal("token-nuevo", login.Token);
            }
            else
            {
                var error = await Assert.ThrowsAsync<ApiClienteException>(
                    () => autenticacion.IniciarSesionAsync(original.DireccionBase, credenciales));
                Assert.Equal(HttpStatusCode.Conflict, error.EstadoHttp);
            }
        }
        finally
        {
            conexion.Cancelar();
            System.IO.File.Delete(ruta);
        }
    }

    private static ConfiguracionServidor Destino()
    {
        Assert.True(ConfiguracionServidor.IntentarCrear("inventario.local", 443, "https", out var configuracion));
        return configuracion;
    }

    private static ClienteApi CrearCliente(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder, TimeSpan? tiempo = null)
        => new(new Transporte(responder), tiempo ?? TimeSpan.FromSeconds(5));

    private static HttpResponseMessage Respuesta(HttpStatusCode codigo, string contenido, string tipo = "application/json")
        => new(codigo) { Content = new StringContent(contenido, Encoding.UTF8, tipo) };

    private static async Task<HttpResponseMessage> EsperarHastaCancelar(HttpRequestMessage solicitud, CancellationToken ct)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, ct);
        return Respuesta(HttpStatusCode.OK, Salud);
    }

    private sealed class Transporte(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => responder(request, cancellationToken);
    }
}
