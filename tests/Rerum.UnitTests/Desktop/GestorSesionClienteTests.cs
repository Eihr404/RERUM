using System.Net;
using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Modules.Autenticacion.ViewModels;
using Rerum.Desktop.Services;

namespace Rerum.UnitTests.Desktop;

public sealed class GestorSesionClienteTests
{
    private static readonly Uri BaseUrl = new("http://127.0.0.1:5246/");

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

    private sealed class ClienteSesionFalso : IClienteAutenticacionApi
    {
        public UsuarioDto? UsuarioMe { get; set; }

        public ApiClienteException? ErrorEnMe { get; set; }

        public bool FallarLogout { get; set; }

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

            return Task.CompletedTask;
        }
    }
}
