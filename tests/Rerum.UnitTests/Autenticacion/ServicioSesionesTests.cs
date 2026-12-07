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
        SesionUsuario sesion = CrearSesion(usuario);
        _unidadDeTrabajo.Sesiones.Sembrar(sesion);

        ResultadoValidacionSesion? resultado = await _servicio.ValidarTokenAsync("token-de-prueba");

        Assert.NotNull(resultado);
        Assert.Same(sesion, resultado.Sesion);
        Assert.Same(usuario, resultado.Usuario);
        Assert.Equal(Ahora, sesion.UltimaActividad);
        Assert.True(sesion.EstaActiva);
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
