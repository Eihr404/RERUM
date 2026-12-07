using System.Diagnostics.CodeAnalysis;
using Rerum.Application.Autenticacion;
using Rerum.Application.Configuration;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.UnitTests.Autenticacion;

[SuppressMessage(
    "Reliability",
    "CA1001:Types that own disposable fields should be disposable",
    Justification = "La unidad de trabajo falsa no administra recursos nativos.")]
public sealed class ServicioAutenticacionTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    private readonly UnidadDeTrabajoFalsa _unidadDeTrabajo = new();
    private readonly ServicioPasswordFalso _passwords = new();
    private readonly GeneradorTokenSesionFalso _tokens = new();
    private readonly RelojFijo _reloj = new(Ahora);
    private readonly AuthOptions _opciones = new() { MaxIntentosFallidos = 3, MinutosBloqueo = 15 };
    private readonly ServicioAutenticacion _servicio;

    public ServicioAutenticacionTests()
    {
        _servicio = new ServicioAutenticacion(
            _unidadDeTrabajo,
            _passwords,
            _tokens,
            _opciones,
            _reloj);
    }

    [Fact]
    public async Task LoginCorrectoCreaSesionYDevuelveToken()
    {
        Usuario usuario = CrearUsuario();
        _unidadDeTrabajo.Usuarios.Sembrar(usuario);

        ResultadoLogin resultado = await _servicio.IniciarSesionAsync(Solicitud());

        Assert.Equal("token-de-prueba", resultado.Token);
        Assert.Same(usuario, resultado.Usuario);

        SesionUsuario sesion = Assert.Single(_unidadDeTrabajo.Sesiones.Elementos);
        Assert.Equal(usuario.Id, sesion.IdUsuario);
        Assert.Equal("hash-del-token", sesion.TokenHash);
        Assert.Equal(EstadoSesion.Activa, sesion.Estado);
        Assert.Equal(Ahora, sesion.FechaInicio);
        Assert.Equal(Ahora, sesion.UltimaActividad);
        Assert.Equal("PC-01", sesion.Equipo);
        Assert.Equal("127.0.0.1", sesion.DireccionIp);
        Assert.True(sesion.EstaActiva);

        Assert.Equal(Ahora, usuario.UltimoAcceso);
        Assert.Equal(0, usuario.IntentosFallidos);
        Assert.Null(usuario.BloqueadoHasta);

        Assert.Contains(
            _unidadDeTrabajo.Auditoria.Elementos,
            registro => registro.Accion == "LOGIN" && registro.IdUsuario == usuario.Id);
    }

    [Fact]
    public async Task PasswordIncorrectaIncrementaIntentosYNoCreaSesion()
    {
        Usuario usuario = CrearUsuario();
        _unidadDeTrabajo.Usuarios.Sembrar(usuario);

        AutenticacionFallidaException excepcion = await Assert.ThrowsAsync<AutenticacionFallidaException>(
            () => _servicio.IniciarSesionAsync(Solicitud(password: "incorrecta")));

        Assert.Equal(MotivoFalloAutenticacion.CredencialesInvalidas, excepcion.Motivo);
        Assert.Equal(1, usuario.IntentosFallidos);
        Assert.Empty(_unidadDeTrabajo.Sesiones.Elementos);
        Assert.Contains(
            _unidadDeTrabajo.Auditoria.Elementos,
            registro => registro.Accion == "LOGIN_FALLIDO" && registro.IdUsuario is null
                && registro.IdEntidad == usuario.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public async Task UsuarioInexistenteDevuelveCredencialesInvalidasSinSesion()
    {
        AutenticacionFallidaException excepcion = await Assert.ThrowsAsync<AutenticacionFallidaException>(
            () => _servicio.IniciarSesionAsync(Solicitud(usuario: "nadie")));

        Assert.Equal(MotivoFalloAutenticacion.CredencialesInvalidas, excepcion.Motivo);
        Assert.Empty(_unidadDeTrabajo.Sesiones.Elementos);
        Assert.Contains(
            _unidadDeTrabajo.Auditoria.Elementos,
            registro => registro.Accion == "LOGIN_FALLIDO" && registro.IdUsuario is null);
    }

    [Fact]
    public async Task IntentosFallidosAlcanzarElMaximoBloqueanLaCuenta()
    {
        Usuario usuario = CrearUsuario();
        _unidadDeTrabajo.Usuarios.Sembrar(usuario);

        for (int intento = 0; intento < 3; intento++)
        {
            await Assert.ThrowsAsync<AutenticacionFallidaException>(
                () => _servicio.IniciarSesionAsync(Solicitud(password: "incorrecta")));
        }

        Assert.Equal(0, usuario.IntentosFallidos);
        Assert.Equal(Ahora.AddMinutes(15), usuario.BloqueadoHasta);

        AutenticacionFallidaException excepcion = await Assert.ThrowsAsync<AutenticacionFallidaException>(
            () => _servicio.IniciarSesionAsync(Solicitud()));

        Assert.Equal(MotivoFalloAutenticacion.CuentaBloqueada, excepcion.Motivo);
        Assert.Empty(_unidadDeTrabajo.Sesiones.Elementos);
    }

    [Fact]
    public async Task CuentaBloqueadaRechazaAunqueLaPasswordSeaCorrecta()
    {
        Usuario usuario = CrearUsuario();
        usuario.BloqueadoHasta = Ahora.AddMinutes(5);
        _unidadDeTrabajo.Usuarios.Sembrar(usuario);

        AutenticacionFallidaException excepcion = await Assert.ThrowsAsync<AutenticacionFallidaException>(
            () => _servicio.IniciarSesionAsync(Solicitud()));

        Assert.Equal(MotivoFalloAutenticacion.CuentaBloqueada, excepcion.Motivo);
        Assert.Empty(_unidadDeTrabajo.Sesiones.Elementos);
    }

    [Fact]
    public async Task CuentaInactivaRechazaElIngreso()
    {
        Usuario usuario = CrearUsuario();
        usuario.Activo = false;
        _unidadDeTrabajo.Usuarios.Sembrar(usuario);

        AutenticacionFallidaException excepcion = await Assert.ThrowsAsync<AutenticacionFallidaException>(
            () => _servicio.IniciarSesionAsync(Solicitud()));

        Assert.Equal(MotivoFalloAutenticacion.CuentaInactiva, excepcion.Motivo);
        Assert.Empty(_unidadDeTrabajo.Sesiones.Elementos);
    }

    [Fact]
    public async Task SegundaSesionSeRechazaYNoCierraLaExistente()
    {
        Usuario usuario = CrearUsuario();
        _unidadDeTrabajo.Usuarios.Sembrar(usuario);

        SesionUsuario existente = new()
        {
            IdUsuario = usuario.Id,
            TokenHash = "hash-anterior",
            Estado = EstadoSesion.Activa,
            FechaInicio = Ahora.AddMinutes(-10),
            UltimaActividad = Ahora.AddMinutes(-5)
        };

        _unidadDeTrabajo.Sesiones.Sembrar(existente);

        AutenticacionFallidaException excepcion = await Assert.ThrowsAsync<AutenticacionFallidaException>(
            () => _servicio.IniciarSesionAsync(Solicitud()));

        Assert.Equal(MotivoFalloAutenticacion.SesionActiva, excepcion.Motivo);
        SesionUsuario unica = Assert.Single(_unidadDeTrabajo.Sesiones.Elementos);
        Assert.Same(existente, unica);
        Assert.True(unica.EstaActiva);
        Assert.Equal(EstadoSesion.Activa, unica.Estado);
        Assert.Equal(0, usuario.IntentosFallidos);
    }

    [Fact]
    public async Task SesionVencidaPorInactividadSeCierraYPermiteUnNuevoLogin()
    {
        Usuario usuario = CrearUsuario();
        _unidadDeTrabajo.Usuarios.Sembrar(usuario);

        SesionUsuario vencida = new()
        {
            IdUsuario = usuario.Id,
            TokenHash = "hash-anterior",
            Estado = EstadoSesion.Activa,
            FechaInicio = Ahora.AddHours(-1),
            UltimaActividad = Ahora.AddMinutes(-31)
        };

        _unidadDeTrabajo.Sesiones.Sembrar(vencida);

        ResultadoLogin resultado = await _servicio.IniciarSesionAsync(Solicitud());

        Assert.Equal("token-de-prueba", resultado.Token);
        Assert.Equal(EstadoSesion.Cerrada, vencida.Estado);
        Assert.Equal(Ahora, vencida.FechaFin);
        Assert.Single(
            _unidadDeTrabajo.Sesiones.Elementos,
            sesion => sesion.EstaActiva && sesion.TokenHash == "hash-del-token");
    }

    [Fact]
    public async Task LoginCorrectoRestableceIntentosYDesbloqueaLaCuentaVencida()
    {
        Usuario usuario = CrearUsuario();
        usuario.IntentosFallidos = 2;
        usuario.BloqueadoHasta = Ahora.AddMinutes(-1);
        _unidadDeTrabajo.Usuarios.Sembrar(usuario);

        await _servicio.IniciarSesionAsync(Solicitud());

        Assert.Equal(0, usuario.IntentosFallidos);
        Assert.Null(usuario.BloqueadoHasta);
        Assert.Single(_unidadDeTrabajo.Sesiones.Elementos);
    }

    [Fact]
    public async Task LoginCorrectoRegeneraElHashCuandoLaPoliticaCambio()
    {
        Usuario usuario = CrearUsuario();
        _unidadDeTrabajo.Usuarios.Sembrar(usuario);
        _passwords.NecesitaRehashActual = true;

        await _servicio.IniciarSesionAsync(Solicitud());

        Assert.Equal(1, _passwords.VecesGenerado);
        Assert.Equal("hash-regenerado", usuario.PasswordHash);
    }

    [Fact]
    public async Task DatosDeEquipoYDireccionSeTruncanAlTamanoDeLaColumna()
    {
        Usuario usuario = CrearUsuario();
        _unidadDeTrabajo.Usuarios.Sembrar(usuario);

        string equipo = new('E', 200);
        string direccion = new('1', 100);

        await _servicio.IniciarSesionAsync(Solicitud(equipo: equipo, ip: direccion));

        SesionUsuario sesion = Assert.Single(_unidadDeTrabajo.Sesiones.Elementos);
        Assert.Equal(100, sesion.Equipo?.Length);
        Assert.Equal(45, sesion.DireccionIp?.Length);
    }

    [Fact]
    public async Task PasswordVaciaSeRechazaSinCrearSesion()
    {
        Usuario usuario = CrearUsuario();
        _unidadDeTrabajo.Usuarios.Sembrar(usuario);

        AutenticacionFallidaException excepcion = await Assert.ThrowsAsync<AutenticacionFallidaException>(
            () => _servicio.IniciarSesionAsync(Solicitud(password: string.Empty)));

        Assert.Equal(MotivoFalloAutenticacion.CredencialesInvalidas, excepcion.Motivo);
        Assert.Empty(_unidadDeTrabajo.Sesiones.Elementos);
    }

    [Fact]
    public async Task CambioPasswordCorrectoActualizaHashYQuitaLaObligacion()
    {
        Usuario usuario = CrearUsuario();
        _unidadDeTrabajo.Usuarios.Sembrar(usuario);

        await _servicio.CambiarPasswordAsync(SolicitudCambio());

        Assert.False(usuario.DebeCambiarPassword);
        Assert.Equal("hash-regenerado", usuario.PasswordHash);
        Assert.Equal(1, _passwords.VecesGenerado);
        Assert.Contains(
            _unidadDeTrabajo.Auditoria.Elementos,
            registro => registro.Accion == "CAMBIO_PASSWORD" && registro.IdUsuario == usuario.Id);
    }

    [Fact]
    public async Task CambioPasswordConActualIncorrectaNoModificaLaCuenta()
    {
        Usuario usuario = CrearUsuario();
        _unidadDeTrabajo.Usuarios.Sembrar(usuario);

        CambioPasswordFallidaException excepcion = await Assert.ThrowsAsync<CambioPasswordFallidaException>(
            () => _servicio.CambiarPasswordAsync(
                SolicitudCambio(passwordActual: "incorrecta")));

        Assert.Equal(MotivoFalloCambioPassword.PasswordActualIncorrecta, excepcion.Motivo);
        Assert.Equal("hash-almacenado", usuario.PasswordHash);
        Assert.True(usuario.DebeCambiarPassword);
        Assert.Equal(0, _passwords.VecesGenerado);
        Assert.Contains(
            _unidadDeTrabajo.Auditoria.Elementos,
            registro => registro.Accion == "CAMBIO_PASSWORD_FALLIDO"
                && registro.IdUsuario == usuario.Id);
    }

    [Fact]
    public async Task CambioPasswordReutilizadaSeRechaza()
    {
        Usuario usuario = CrearUsuario();
        _unidadDeTrabajo.Usuarios.Sembrar(usuario);

        CambioPasswordFallidaException excepcion = await Assert.ThrowsAsync<CambioPasswordFallidaException>(
            () => _servicio.CambiarPasswordAsync(
                SolicitudCambio(passwordNueva: _passwords.PasswordCorrecta)));

        Assert.Equal(MotivoFalloCambioPassword.PasswordReutilizada, excepcion.Motivo);
        Assert.Equal("hash-almacenado", usuario.PasswordHash);
        Assert.Equal(0, _passwords.VecesGenerado);
    }

    [Fact]
    public async Task CambioPasswordQueNoCumpleLaPoliticaSeRechaza()
    {
        Usuario usuario = CrearUsuario();
        _unidadDeTrabajo.Usuarios.Sembrar(usuario);

        CambioPasswordFallidaException excepcion = await Assert.ThrowsAsync<CambioPasswordFallidaException>(
            () => _servicio.CambiarPasswordAsync(SolicitudCambio(passwordNueva: "corta")));

        Assert.Equal(MotivoFalloCambioPassword.PasswordNoCumplePolitica, excepcion.Motivo);
        Assert.Equal("hash-almacenado", usuario.PasswordHash);
        Assert.Equal(0, _passwords.VecesGenerado);
    }

    [Fact]
    public async Task CambioPasswordDeCuentaInactivaSeRechaza()
    {
        Usuario usuario = CrearUsuario();
        usuario.Activo = false;
        _unidadDeTrabajo.Usuarios.Sembrar(usuario);

        CambioPasswordFallidaException excepcion = await Assert.ThrowsAsync<CambioPasswordFallidaException>(
            () => _servicio.CambiarPasswordAsync(SolicitudCambio()));

        Assert.Equal(MotivoFalloCambioPassword.CuentaNoDisponible, excepcion.Motivo);
        Assert.Equal("hash-almacenado", usuario.PasswordHash);
        Assert.Equal(0, _passwords.VecesGenerado);
    }

    [Fact]
    public async Task SesionVencidaPorDuracionAbsolutaSeCierraYPermiteUnNuevoLogin()
    {
        Usuario usuario = CrearUsuario();
        _unidadDeTrabajo.Usuarios.Sembrar(usuario);

        SesionUsuario vencida = new()
        {
            IdUsuario = usuario.Id,
            TokenHash = "hash-anterior",
            Estado = EstadoSesion.Activa,
            FechaInicio = Ahora.AddHours(-8),
            UltimaActividad = Ahora.AddMinutes(-1)
        };

        _unidadDeTrabajo.Sesiones.Sembrar(vencida);

        ResultadoLogin resultado = await _servicio.IniciarSesionAsync(Solicitud());

        Assert.Equal("token-de-prueba", resultado.Token);
        Assert.Equal(EstadoSesion.Cerrada, vencida.Estado);
        Assert.Equal(Ahora, vencida.FechaFin);
    }

    [Fact]
    public async Task AuditoriaNoExponePasswordsNiTokenEnClaro()
    {
        Usuario usuario = CrearUsuario();
        _unidadDeTrabajo.Usuarios.Sembrar(usuario);

        await _servicio.IniciarSesionAsync(Solicitud(password: "ClaveSegura2026!"));
        await _servicio.CambiarPasswordAsync(SolicitudCambio(
            passwordActual: "ClaveSegura2026!",
            passwordNueva: "NuevaClaveSegura2026!"));

        Assert.All(
            _unidadDeTrabajo.Auditoria.Elementos,
            registro =>
            {
                string contenido = $"{registro.DatosAntes} {registro.DatosDespues} {registro.IdEntidad}";
                Assert.DoesNotContain("ClaveSegura2026!", contenido, StringComparison.Ordinal);
                Assert.DoesNotContain("NuevaClaveSegura2026!", contenido, StringComparison.Ordinal);
                Assert.DoesNotContain("token-de-prueba", contenido, StringComparison.Ordinal);
            });
    }

    private static SolicitudLogin Solicitud(
        string usuario = "admin.inicial",
        string password = "ClaveSegura2026!",
        string? equipo = "PC-01",
        string? ip = "127.0.0.1")
        => new()
        {
            Usuario = usuario,
            Password = password,
            Equipo = equipo,
            DireccionIp = ip
        };

    private static SolicitudCambioPassword SolicitudCambio(
        string passwordActual = "ClaveSegura2026!",
        string passwordNueva = "NuevaClaveSegura2026!",
        string? equipo = "PC-01",
        string? ip = "127.0.0.1")
        => new()
        {
            IdUsuario = 1,
            PasswordActual = passwordActual,
            PasswordNueva = passwordNueva,
            Equipo = equipo,
            DireccionIp = ip
        };

    private static Usuario CrearUsuario() => new()
    {
        Id = 1,
        Cedula = "0102030405",
        Nombres = "Administrador Inicial",
        Telefono = "0999999999",
        Cargo = "Administrador",
        Rol = RolUsuario.Admin,
        Username = "admin.inicial",
        PasswordHash = "hash-almacenado",
        Activo = true,
        DebeCambiarPassword = true
    };
}
