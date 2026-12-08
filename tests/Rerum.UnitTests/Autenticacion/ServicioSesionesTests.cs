using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Rerum.Application.Autenticacion;
using Rerum.Application.Configuration;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.UnitTests.Autenticacion;

[SuppressMessage(
    "Reliability",
    "CA1001:Types that own disposable fields should be disposable",
    Justification = "La unidad de trabajo falsa no administra recursos nativos.")]
public sealed class ServicioSesionesTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);

    private readonly UnidadDeTrabajoFalsa _unidadDeTrabajo = new();
    private readonly GeneradorTokenSesionFalso _tokens = new();
    private readonly RelojFijo _reloj = new(Ahora);
    private readonly ServicioSesiones _servicio;

    public ServicioSesionesTests()
    {
        _servicio = new ServicioSesiones(
            _unidadDeTrabajo,
            _tokens,
            new AuthOptions { TokenHoras = 8, InactividadMinutos = 30 },
            _reloj);
    }

    [Fact]
    public async Task TokenValidoDevuelveLaSesionYActualizaLaActividad()
    {
        Usuario usuario = CrearUsuario();
        _unidadDeTrabajo.Usuarios.Sembrar(usuario);
        SesionUsuario sesion = CrearSesion(usuario);
        _unidadDeTrabajo.Sesiones.Sembrar(sesion);

        ResultadoValidacionSesion? resultado = await _servicio.ValidarTokenAsync("token-de-prueba");

        Assert.NotNull(resultado);
        Assert.Same(sesion, resultado.Sesion);
        Assert.Same(usuario, resultado.Usuario);
        Assert.Equal(Ahora, sesion.UltimaActividad);
        Assert.True(sesion.EstaActiva);
    }

    [Fact]
    public async Task SondeoNoExtiendeInactividadYLaSesionExpira()
    {
        var sesion = CrearSesion(CrearUsuario(), actividad: Ahora.AddMinutes(-29));
        _unidadDeTrabajo.Sesiones.Sembrar(sesion);

        Assert.NotNull(await _servicio.ValidarTokenAsync("token-de-prueba", registrarActividad: false));
        Assert.Equal(Ahora.AddMinutes(-29), sesion.UltimaActividad);

        _reloj.Ahora = Ahora.AddMinutes(2);
        Assert.Null(await _servicio.ValidarTokenAsync("token-de-prueba", registrarActividad: false));
        Assert.Equal(EstadoSesion.Cerrada, sesion.Estado);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task TokenVacioOAusenteDevuelveNull(string? token)
    {
        Usuario usuario = CrearUsuario();
        _unidadDeTrabajo.Sesiones.Sembrar(CrearSesion(usuario));

        Assert.Null(await _servicio.ValidarTokenAsync(token));
    }

    [Fact]
    public async Task TokenDesconocidoDevuelveNull()
    {
        Usuario usuario = CrearUsuario();
        _unidadDeTrabajo.Sesiones.Sembrar(CrearSesion(usuario, hash: "otro-hash"));

        Assert.Null(await _servicio.ValidarTokenAsync("token-de-prueba"));
    }

    [Fact]
    public async Task SesionCerradaDevuelveNull()
    {
        Usuario usuario = CrearUsuario();
        SesionUsuario sesion = CrearSesion(usuario);
        sesion.Estado = EstadoSesion.Cerrada;
        _unidadDeTrabajo.Sesiones.Sembrar(sesion);

        Assert.Null(await _servicio.ValidarTokenAsync("token-de-prueba"));
    }

    [Fact]
    public async Task SesionVencidaPorInactividadSeCierraYDevuelveNull()
    {
        Usuario usuario = CrearUsuario();
        SesionUsuario sesion = CrearSesion(
            usuario,
            actividad: Ahora.AddMinutes(-30));
        _unidadDeTrabajo.Sesiones.Sembrar(sesion);

        Assert.Null(await _servicio.ValidarTokenAsync("token-de-prueba"));
        Assert.Equal(EstadoSesion.Cerrada, sesion.Estado);
        Assert.Equal(Ahora, sesion.FechaFin);
    }

    [Fact]
    public async Task SesionVencidaPorDuracionAbsolutaSeCierraYDevuelveNull()
    {
        Usuario usuario = CrearUsuario();
        SesionUsuario sesion = CrearSesion(
            usuario,
            inicio: Ahora.AddHours(-8),
            actividad: Ahora.AddMinutes(-1));
        _unidadDeTrabajo.Sesiones.Sembrar(sesion);

        Assert.Null(await _servicio.ValidarTokenAsync("token-de-prueba"));
        Assert.Equal(EstadoSesion.Cerrada, sesion.Estado);
        Assert.Equal(Ahora, sesion.FechaFin);
    }

    [Fact]
    public async Task CuentaInactivaCierraLaSesionYDevuelveNull()
    {
        Usuario usuario = CrearUsuario();
        usuario.Activo = false;
        SesionUsuario sesion = CrearSesion(usuario);
        _unidadDeTrabajo.Sesiones.Sembrar(sesion);

        Assert.Null(await _servicio.ValidarTokenAsync("token-de-prueba"));
        Assert.Equal(EstadoSesion.Cerrada, sesion.Estado);
        Assert.Equal(Ahora, sesion.FechaFin);
    }

    [Fact]
    public async Task LogoutCierraLaSesionYRegistraAuditoria()
    {
        Usuario usuario = CrearUsuario();
        SesionUsuario sesion = CrearSesion(usuario);
        _unidadDeTrabajo.Sesiones.Sembrar(sesion);

        bool cerrada = await _servicio.CerrarSesionAsync(sesion.Id, usuario.Id);

        Assert.True(cerrada);
        Assert.False(sesion.EstaActiva);
        Assert.Equal(EstadoSesion.Cerrada, sesion.Estado);
        Assert.Equal(Ahora, sesion.FechaFin);
        Assert.Contains(
            _unidadDeTrabajo.Auditoria.Elementos,
            registro => registro.Accion == "LOGOUT" && registro.IdUsuario == usuario.Id);
    }

    [Fact]
    public async Task LogoutDeOtroUsuarioNoCierraLaSesion()
    {
        Usuario usuario = CrearUsuario();
        SesionUsuario sesion = CrearSesion(usuario);
        _unidadDeTrabajo.Sesiones.Sembrar(sesion);

        Assert.False(await _servicio.CerrarSesionAsync(sesion.Id, usuario.Id + 1));
        Assert.True(sesion.EstaActiva);
        Assert.Empty(_unidadDeTrabajo.Auditoria.Elementos);
    }

    [Fact]
    public async Task LogoutDeUnaSesionYaCerradaNoLaModifica()
    {
        Usuario usuario = CrearUsuario();
        SesionUsuario sesion = CrearSesion(usuario);
        sesion.Cerrar(Ahora.AddMinutes(-1));
        _unidadDeTrabajo.Sesiones.Sembrar(sesion);

        Assert.False(await _servicio.CerrarSesionAsync(sesion.Id, usuario.Id));
        Assert.Equal(Ahora.AddMinutes(-1), sesion.FechaFin);
        Assert.Empty(_unidadDeTrabajo.Auditoria.Elementos);
    }

    [Fact]
    public async Task RevocacionMarcaTodasLasSesionesActivasYAuditaAlAdministrador()
    {
        SembrarAdministradorRevocacion();
        Usuario usuario = CrearUsuario();
        usuario.Rol = RolUsuario.Asistente;
        _unidadDeTrabajo.Usuarios.Sembrar(usuario);
        SesionUsuario primera = CrearSesion(usuario);
        SesionUsuario segunda = CrearSesion(usuario, hash: "otro-hash");
        _unidadDeTrabajo.Sesiones.Sembrar(primera);
        _unidadDeTrabajo.Sesiones.Sembrar(segunda);

        int revocadas = await _servicio.RevocarSesionesUsuarioAsync(usuario.Id, idAdministrador: 99);

        Assert.Equal(2, revocadas);
        Assert.All(
            _unidadDeTrabajo.Sesiones.Elementos,
            sesion =>
            {
                Assert.Equal(EstadoSesion.Revocada, sesion.Estado);
                Assert.Equal(Ahora, sesion.FechaFin);
            });

        Auditoria registro = Assert.Single(
            _unidadDeTrabajo.Auditoria.Elementos,
            auditoria => auditoria.Accion == "SESION_REVOCADA");
        Assert.Equal(99, registro.IdUsuario);
        Assert.Equal(usuario.Id.ToString(CultureInfo.InvariantCulture), registro.IdEntidad);
    }

    [Fact]
    public async Task RevocacionSinSesionesActivasDevuelveCero()
    {
        SembrarAdministradorRevocacion();
        Usuario objetivo = CrearUsuario();
        objetivo.Rol = RolUsuario.Asistente;
        _unidadDeTrabajo.Usuarios.Sembrar(objetivo);
        Assert.Equal(
            0,
            await _servicio.RevocarSesionesUsuarioAsync(idUsuario: objetivo.Id, idAdministrador: 99));
        Assert.Empty(_unidadDeTrabajo.Auditoria.Elementos);
    }

    [Fact]
    public async Task AdministradorOrdinarioNoPuedeRevocarSesionesDeOtroAdministrador()
    {
        SembrarAdministradorRevocacion();
        Usuario objetivo = CrearUsuario();
        objetivo.Id = 2;
        objetivo.Rol = RolUsuario.Admin;
        objetivo.DebeCambiarPassword = false;
        _unidadDeTrabajo.Usuarios.Sembrar(objetivo);
        SesionUsuario sesion = CrearSesion(objetivo);
        _unidadDeTrabajo.Sesiones.Sembrar(sesion);

        await Assert.ThrowsAsync<Rerum.Application.Operaciones.AccesoOperacionDenegadoException>(
            () => _servicio.RevocarSesionesUsuarioAsync(objetivo.Id, idAdministrador: 99));

        Assert.Equal(EstadoSesion.Activa, sesion.Estado);
        Assert.Empty(_unidadDeTrabajo.Auditoria.Elementos);
    }

    private void SembrarAdministradorRevocacion()
    {
        Usuario administrador = CrearUsuario();
        administrador.Id = 99;
        administrador.Rol = RolUsuario.Admin;
        administrador.DebeCambiarPassword = false;
        _unidadDeTrabajo.Usuarios.Sembrar(administrador);
    }

    [Fact]
    public async Task SesionEnUltimoSegundoAntesDeExpirarSigueSiendoValida()
    {
        Usuario usuario = CrearUsuario();
        SesionUsuario sesion = CrearSesion(
            usuario,
            inicio: Ahora.AddHours(-8).AddSeconds(1),
            actividad: Ahora.AddMinutes(-30).AddSeconds(1));
        _unidadDeTrabajo.Sesiones.Sembrar(sesion);

        ResultadoValidacionSesion? resultado = await _servicio.ValidarTokenAsync("token-de-prueba");

        Assert.NotNull(resultado);
        Assert.True(sesion.EstaActiva);
        Assert.Equal(Ahora, sesion.UltimaActividad);
    }

    private static SesionUsuario CrearSesion(
        Usuario usuario,
        string hash = "hash-del-token",
        DateTimeOffset? inicio = null,
        DateTimeOffset? actividad = null)
        => new()
        {
            IdUsuario = usuario.Id,
            Usuario = usuario,
            TokenHash = hash,
            FechaInicio = inicio ?? Ahora.AddHours(-1),
            UltimaActividad = actividad ?? Ahora.AddMinutes(-5),
            Estado = EstadoSesion.Activa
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
        Activo = true
    };
}
