using System.Net;
using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Modules.Autenticacion.ViewModels;
using Rerum.Desktop.Services;

namespace Rerum.UnitTests.Desktop;

public sealed class GestorSesionClienteTests
{
    private static readonly Uri BaseUrl = new("https://127.0.0.1:5246/");

    [Fact]
    public async Task VerificarSesionValidaActualizaUsuarioEnAlmacen()
    {
        AlmacenSesionEnMemoria almacen = CrearAlmacenConSesion();
        ClienteSesionFalso cliente = new()
        {
            UsuarioMe = new UsuarioDto
            {
                Id = 1,
                Usuario = "asistente.uno",
                Nombres = "Asistente Actualizado",
                Rol = "r_asistente",
                Activo = true,
                SoloLectura = true
            }
        };
        GestorSesionCliente gestor = new(cliente, almacen);

        EstadoVerificacionSesion estado = await gestor.VerificarSesionAsync();

        Assert.Equal(EstadoVerificacionSesion.Valida, estado);
        Assert.True(almacen.EstaAutenticado);
        Assert.Equal("Asistente Actualizado", almacen.UsuarioActual!.Nombres);
        Assert.True(almacen.UsuarioActual.SoloLectura);
    }

    [Fact]
    public async Task VerificarSesionCon401LimpiaAlmacenYEmiteExpiradaORevocada()
    {
        AlmacenSesionEnMemoria almacen = CrearAlmacenConSesion();
        ClienteSesionFalso cliente = new()
        {
            ErrorEnMe = new ApiClienteException(
                HttpStatusCode.Unauthorized,
                "no_autenticado",
                "La sesión no es válida o ha vencido.")
        };
        GestorSesionCliente gestor = new(cliente, almacen);

        SesionFinalizadaEventArgs? evento = null;
        gestor.SesionFinalizada += (_, args) => evento = args;

        EstadoVerificacionSesion estado = await gestor.VerificarSesionAsync();

        Assert.Equal(EstadoVerificacionSesion.Invalida, estado);
        Assert.False(almacen.EstaAutenticado);
        Assert.NotNull(evento);
        Assert.Equal(MotivoCierreSesion.ExpiradaORevocada, evento.Motivo);
        Assert.Equal(GestorSesionCliente.MensajeSesionExpirada, evento.Mensaje);
    }

    [Fact]
    public async Task VerificarSesionConFalloDeRedMantieneLaSesionEnMemoria()
    {
        AlmacenSesionEnMemoria almacen = CrearAlmacenConSesion();
        ClienteSesionFalso cliente = new()
        {
            ErrorEnMe = new ApiClienteException(
                HttpStatusCode.ServiceUnavailable,
                "servidor_no_disponible",
                "Sin conexión.")
        };
        GestorSesionCliente gestor = new(cliente, almacen);

        bool finalizada = false;
        gestor.SesionFinalizada += (_, _) => finalizada = true;

        EstadoVerificacionSesion estado = await gestor.VerificarSesionAsync();

        Assert.Equal(EstadoVerificacionSesion.ErrorConexion, estado);
        Assert.True(almacen.EstaAutenticado);
        Assert.False(finalizada);
    }

    [Fact]
    public async Task CerrarSesionLlamaLogoutYLimpiaAlmacenAunqueFalleLaRed()
    {
        AlmacenSesionEnMemoria almacen = CrearAlmacenConSesion();
        ClienteSesionFalso cliente = new() { FallarLogout = true };
        GestorSesionCliente gestor = new(cliente, almacen);

        SesionFinalizadaEventArgs? evento = null;
        gestor.SesionFinalizada += (_, args) => evento = args;

        await gestor.CerrarSesionAsync();

        Assert.Equal(1, cliente.LlamadasLogout);
        Assert.False(almacen.EstaAutenticado);
        Assert.NotNull(evento);
        Assert.Equal(MotivoCierreSesion.Manual, evento.Motivo);
        Assert.Null(almacen.Token);
        Assert.Null(almacen.UsuarioActual);
        Assert.NotNull(evento.Mensaje);
    }

    [Fact]
    public async Task LogoutAsincronoNotificaEnElContextoDelShell()
    {
        AlmacenSesionEnMemoria almacen = CrearAlmacenConSesion();
        var respuesta = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cliente = new ClienteSesionFalso { LogoutPendiente = respuesta.Task };
        var gestor = new GestorSesionCliente(cliente, almacen);
        using var shell = new MainWindowViewModel(almacen, gestor);
        var contexto = new ContextoNotificacion();
        var anterior = SynchronizationContext.Current;
        var recibido = new TaskCompletionSource<SynchronizationContext?>(TaskCreationOptions.RunContinuationsAsynchronously);
        shell.SesionFinalizada += (_, _) => recibido.SetResult(SynchronizationContext.Current);

        Task logout;
        SynchronizationContext.SetSynchronizationContext(contexto);
        try
        {
            logout = gestor.CerrarSesionAsync();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(anterior);
        }

        respuesta.SetResult();
        await logout.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Same(contexto, await recibido.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Null(almacen.Token);
        Assert.Null(almacen.UsuarioActual);
    }

    [Fact]
    public async Task CambioDeDestinoDuranteLogoutFinalizaUnaVezYProtegeLaSesionNueva()
    {
        AlmacenSesionEnMemoria almacen = CrearAlmacenConSesion();
        var respuesta = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cliente = new ClienteSesionFalso { LogoutPendiente = respuesta.Task };
        var gestor = new GestorSesionCliente(cliente, almacen);
        var usuario = almacen.UsuarioActual!;
        var eventos = new List<SesionFinalizadaEventArgs>();
        gestor.SesionFinalizada += (_, evento) => eventos.Add(evento);

        Task logout = gestor.CerrarSesionAsync();
        await gestor.CerrarSesionAsync();
        gestor.ManejarNoAutenticado("Cambio de destino");
        gestor.ManejarNoAutenticado();
        almacen.Establecer("token-nuevo", usuario, new Uri("https://localhost:7246/"));
        respuesta.SetResult();
        await logout;

        Assert.Equal("Cambio de destino", Assert.Single(eventos).Mensaje);
        Assert.Equal("token-nuevo", almacen.Token);
        Assert.Equal(1, cliente.LlamadasLogout);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CerrarShellCancelaVerificacionPendiente(bool cambioDestino)
    {
        AlmacenSesionEnMemoria almacen = CrearAlmacenConSesion();
        var cliente = new ClienteSesionFalso { EsperarCancelacionMe = true };
        var gestor = new GestorSesionCliente(cliente, almacen);
        var shell = new MainWindowViewModel(almacen, gestor);
        int eventos = 0;
        shell.SesionFinalizada += (_, _) => eventos++;

        Task verificacion = shell.VerificarSesionAsync();
        if (cambioDestino)
        {
            gestor.ManejarNoAutenticado("Cambio de destino");
        }

        shell.Dispose();
        await verificacion.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(cambioDestino ? 1 : 0, eventos);
    }

    [Fact]
    public async Task LogoutInterrumpeElSondeoYEmiteElMotivoManual()
    {
        AlmacenSesionEnMemoria almacen = CrearAlmacenConSesion();
        var cliente = new ClienteSesionFalso { EsperarCancelacionMe = true };
        var gestor = new GestorSesionCliente(cliente, almacen);
        using var shell = new MainWindowViewModel(almacen, gestor);
        var eventos = new List<MotivoCierreSesion>();
        shell.SesionFinalizada += (_, evento) => eventos.Add(evento.Motivo);

        Task sondeo = shell.VerificarSesionAsync();
        Assert.True(shell.CerrarSesionCommand.CanExecute(null));
        await shell.CerrarSesionAsync();
        await sondeo.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(MotivoCierreSesion.Manual, Assert.Single(eventos));
        Assert.Equal(1, cliente.LlamadasLogout);
        Assert.Null(almacen.Token);
    }

    [Fact]
    public void MainWindowViewModelExponeRolPresidenteYSoloLectura()
    {
        AlmacenSesionEnMemoria almacen = new();
        almacen.Establecer(
            "token-activo",
            new UsuarioDto
            {
                Id = 7,
                Usuario = "asistente.auditor",
                Nombres = "Ana Pérez",
                Rol = "r_asistente",
                Activo = true,
                EsPresidente = false,
                SoloLectura = true
            },
            BaseUrl);

        GestorSesionCliente gestor = new(new ClienteSesionFalso(), almacen);
        using MainWindowViewModel vm = new(almacen, gestor);

        Assert.Equal("Ana Pérez", vm.NombreVisible);
        Assert.Equal("Asistente", vm.RolVisible);
        Assert.False(vm.EsPresidente);
        Assert.True(vm.EsSoloLectura);
        Assert.False(vm.PuedeEscribir);
    }

    [Fact]
    public async Task MainWindowViewModelPropagaCierreCuandoSesionExpira()
    {
        AlmacenSesionEnMemoria almacen = CrearAlmacenConSesion();
        ClienteSesionFalso cliente = new()
        {
            ErrorEnMe = new ApiClienteException(
                HttpStatusCode.Unauthorized,
                "no_autenticado",
                "Sesión revocada.")
        };
        GestorSesionCliente gestor = new(cliente, almacen);
        using MainWindowViewModel vm = new(almacen, gestor);

        SesionFinalizadaEventArgs? evento = null;
        vm.SesionFinalizada += (_, args) => evento = args;

        await vm.VerificarSesionAsync();

        Assert.NotNull(evento);
        Assert.Equal(MotivoCierreSesion.ExpiradaORevocada, evento.Motivo);
        Assert.False(almacen.EstaAutenticado);
    }

    [Fact]
    public async Task MainWindowViewModelMuestraAvisoSiHayFalloTemporalDeRed()
    {
        AlmacenSesionEnMemoria almacen = CrearAlmacenConSesion();
        ClienteSesionFalso cliente = new()
        {
            ErrorEnMe = new ApiClienteException(
                HttpStatusCode.RequestTimeout,
                "tiempo_agotado",
                "Timeout")
        };
        GestorSesionCliente gestor = new(cliente, almacen);
        using MainWindowViewModel vm = new(almacen, gestor);

        await vm.VerificarSesionAsync();

        Assert.True(vm.TieneAvisoConexion);
        Assert.True(almacen.EstaAutenticado);
    }

    private static AlmacenSesionEnMemoria CrearAlmacenConSesion()
    {
        AlmacenSesionEnMemoria almacen = new();
        almacen.Establecer(
            "token-activo",
            new UsuarioDto
            {
                Id = 1,
                Usuario = "presidente.inicial",
                Nombres = "Presidente Inicial",
                Rol = "r_admin",
                Activo = true,
                EsPresidente = true,
                SoloLectura = false
            },
            BaseUrl);
        return almacen;
    }

    private sealed class ContextoNotificacion : SynchronizationContext
    {
        public override void Post(SendOrPostCallback callback, object? state)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                var anterior = Current;
                SetSynchronizationContext(this);
                try
                {
                    callback(state);
                }
                finally
                {
                    SetSynchronizationContext(anterior);
                }
            });
        }
    }

    private sealed class ClienteSesionFalso : IClienteAutenticacionApi
    {
        public UsuarioDto? UsuarioMe { get; set; }

        public ApiClienteException? ErrorEnMe { get; set; }

        public bool FallarLogout { get; set; }

        public Task? LogoutPendiente { get; init; }

        public bool EsperarCancelacionMe { get; init; }

        public int LlamadasLogout { get; private set; }

        public Task<bool> VerificarServidorAsync(Uri urlServidor, CancellationToken cancellationToken = default)
            => Task.FromResult(true);

        public Task<LoginResponse> IniciarSesionAsync(
            Uri urlServidor,
            LoginRequest solicitud,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<UsuarioDto> ObtenerSesionActualAsync(
            Uri urlServidor,
            string token,
            CancellationToken cancellationToken = default)
        {
            if (EsperarCancelacionMe)
            {
                return EsperarMeAsync(cancellationToken);
            }

            if (ErrorEnMe is not null)
            {
                throw ErrorEnMe;
            }

            return Task.FromResult(UsuarioMe ?? new UsuarioDto
            {
                Id = 1,
                Usuario = "presidente.inicial",
                Nombres = "Presidente Inicial",
                Rol = "r_admin",
                Activo = true,
                EsPresidente = true
            });
        }

        private static async Task<UsuarioDto> EsperarMeAsync(CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException();
        }

        public Task CambiarPasswordAsync(
            Uri urlServidor,
            string token,
            CambiarPasswordRequest solicitud,
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task CerrarSesionAsync(
            Uri urlServidor,
            string token,
            CancellationToken cancellationToken = default)
        {
            LlamadasLogout++;
            if (FallarLogout)
            {
                throw new ApiClienteException(
                    HttpStatusCode.ServiceUnavailable,
                    "servidor_no_disponible",
                    "Error de red");
            }

            return LogoutPendiente ?? Task.CompletedTask;
        }
    }
}
