using Rerum.Application.Abstractions;
using Rerum.Application.Usuarios;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.UnitTests.Autenticacion;

namespace Rerum.UnitTests.Usuarios;

public sealed class UsuariosAdministracionServiceTests
{
    [Fact]
    public async Task CrearNormalizaCredencialesYFuerzaCambioDePassword()
    {
        UnidadDeTrabajoFalsa unidad = new();
        UsuariosAdministracionService servicio = CrearServicio(unidad);

        UsuarioAdministrado creado = await servicio.CrearAsync(new CrearUsuario(
            " 0102030405 ", "Asistente Prueba", "0999999999", "Asistente", "r_asistente",
            " ASISTENTE.NUEVO ", "ClaveTemporal2026!", false));

        Assert.Equal("0102030405", creado.Cedula);
        Assert.Equal("asistente.nuevo", creado.Username);
        Assert.True(creado.DebeCambiarPassword);
        Assert.Equal("hash-regenerado", unidad.Usuarios.Elementos.Single(u => u.Id == creado.Id).PasswordHash);
        Assert.True(unidad.Usuarios.Elementos.Single(usuario => usuario.Id == 99).EsPresidente);
        Assert.False(unidad.Usuarios.Elementos.Single(usuario => usuario.Id == creado.Id).EsPresidente);
        Assert.Equal(1, unidad.BloqueosGestionUsuarios);
    }

    [Fact]
    public async Task AdministradorSinPresidentePuedeCrearAsistentePeroNoAdministrador()
    {
        UnidadDeTrabajoFalsa unidad = CrearUnidadSinPresidente();
        UsuariosAdministracionService servicio = CrearServicio(unidad);

        UsuarioAdministrado creada = await servicio.CrearAsync(new CrearUsuario(
            "0102030406", "Cuenta ordinaria", "", "", "r_asistente", "cuenta.nueva", "ClaveTemporal2026!", false));

        Assert.Equal(RolUsuario.Asistente, creada.Rol);
        Assert.False(creada.EsPresidente);
        Assert.False(unidad.Usuarios.Elementos[0].EsPresidente);
        Assert.False(unidad.Usuarios.Elementos.Single(usuario => usuario.Id == creada.Id).EsPresidente);

        await Assert.ThrowsAsync<Rerum.Application.Operaciones.AccesoOperacionDenegadoException>(() => servicio.CrearAsync(new CrearUsuario(
            "0102030407", "Admin ordinario", "", "", "r_admin", "admin.nuevo", "ClaveTemporal2026!", false)));
    }

    [Fact]
    public async Task PresidenteCambiaRolRevocaSesionesYAuditaRolesAnteriorYNuevo()
    {
        UnidadDeTrabajoFalsa unidad = new();
        Usuario presidente = Cuenta(1, "0102030405", "presidente", RolUsuario.Admin, presidente: true);
        presidente.DebeCambiarPassword = false;
        Usuario asistente = Cuenta(2, "0102030406", "asistente", RolUsuario.Asistente);
        asistente.DebeCambiarPassword = true;
        unidad.Usuarios.Sembrar(presidente);
        unidad.Usuarios.Sembrar(asistente);
        unidad.Sesiones.Sembrar(new SesionUsuario { IdUsuario = 2, TokenHash = "sesion", Estado = EstadoSesion.Activa });
        var servicio = new UsuariosAdministracionService(unidad, new ContextoUsuarioFalso(presidente),
            new ServicioPasswordFalso(), TimeProvider.System);

        UsuarioAdministrado cambio = await servicio.CambiarRolAsync(2,
            new CambioRolUsuario("r_admin", false, "ClaveSegura2026!"));

        Assert.Equal(RolUsuario.Admin, asistente.Rol);
        Assert.False(asistente.SoloLectura);
        Assert.Equal(EstadoSesion.Revocada, Assert.Single(unidad.Sesiones.Elementos).Estado);
        Assert.Equal("ROL_USUARIO_CAMBIADO", unidad.Auditoria.Elementos[0].Accion);
        Assert.Contains("r_asistente", unidad.Auditoria.Elementos[0].DatosAntes);
        Assert.Contains("r_admin", unidad.Auditoria.Elementos[0].DatosDespues);
        Assert.Equal(RolUsuario.Admin, cambio.Rol);

        UsuarioAdministrado degradada = await servicio.CambiarRolAsync(2,
            new CambioRolUsuario("r_asistente", true, "ClaveSegura2026!"));

        Assert.Equal(RolUsuario.Asistente, degradada.Rol);
        Assert.True(degradada.SoloLectura);
        Assert.True(asistente.DebeCambiarPassword);
        Assert.Equal(2, unidad.Auditoria.Elementos.Count(evento => evento.Accion == "ROL_USUARIO_CAMBIADO"));
        Assert.Contains("r_admin", unidad.Auditoria.Elementos[1].DatosAntes);
        Assert.Contains("r_asistente", unidad.Auditoria.Elementos[1].DatosDespues);
    }

    [Fact]
    public async Task AdministradorOrdinarioNoPuedeModificarCuentaAdminNiRestablecerPassword()
    {
        UnidadDeTrabajoFalsa unidad = new();
        Usuario actor = Cuenta(1, "0102030405", "admin", RolUsuario.Admin);
        actor.DebeCambiarPassword = false;
        unidad.Usuarios.Sembrar(actor);
        unidad.Usuarios.Sembrar(Cuenta(2, "0102030406", "admin2", RolUsuario.Admin));
        var servicio = new UsuariosAdministracionService(unidad, new ContextoUsuarioFalso(actor),
            new ServicioPasswordFalso(), TimeProvider.System);

        await Assert.ThrowsAsync<Rerum.Application.Operaciones.AccesoOperacionDenegadoException>(() =>
            servicio.ActualizarAsync(2, Solicitud()));
        await Assert.ThrowsAsync<Rerum.Application.Operaciones.AccesoOperacionDenegadoException>(() =>
            servicio.RestablecerPasswordAsync(2, "ClaveTemporal2026!"));
    }

    [Fact]
    public async Task EditarActivarDesactivarYSoloLecturaFuncionanSinPresidenteActivo()
    {
        UnidadDeTrabajoFalsa unidad = CrearUnidadSinPresidente();
        Usuario objetivo = Cuenta(2, "0102030406", "asistente", RolUsuario.Asistente);
        objetivo.Activo = false;
        unidad.Usuarios.Sembrar(objetivo);
        UsuariosAdministracionService servicio = CrearServicio(unidad);

        UsuarioAdministrado activado = await servicio.ActualizarAsync(objetivo.Id,
            Solicitud(activo: true, soloLectura: true));
        UsuarioAdministrado desactivado = await servicio.ActualizarAsync(objetivo.Id,
            Solicitud(activo: false, soloLectura: false));

        Assert.True(activado.Activo);
        Assert.True(activado.SoloLectura);
        Assert.False(desactivado.Activo);
        Assert.False(desactivado.SoloLectura);
        Assert.False(unidad.Usuarios.Elementos[0].EsPresidente);
    }

    [Fact]
    public async Task RestablecerPasswordYRevocarSesionesFuncionanSinPresidenteActivo()
    {
        UnidadDeTrabajoFalsa unidad = CrearUnidadSinPresidente();
        Usuario objetivo = Cuenta(2, "0102030406", "asistente", RolUsuario.Asistente);
        unidad.Usuarios.Sembrar(objetivo);
        unidad.Sesiones.Sembrar(new SesionUsuario { IdUsuario = objetivo.Id, TokenHash = "hash", Estado = EstadoSesion.Activa });
        UsuariosAdministracionService servicio = CrearServicio(unidad);

        await servicio.RestablecerPasswordAsync(objetivo.Id, "ClaveTemporal2026!");

        Assert.True(objetivo.DebeCambiarPassword);
        Assert.Equal(EstadoSesion.Revocada, unidad.Sesiones.Elementos.Single().Estado);
        Assert.False(unidad.Usuarios.Elementos[0].EsPresidente);
    }

    [Fact]
    public async Task CrearRechazaCedulaDuplicada()
    {
        UnidadDeTrabajoFalsa unidad = new();
        unidad.Usuarios.Sembrar(Cuenta(1, "0102030405", "admin", RolUsuario.Admin, presidente: true));
        UsuariosAdministracionService servicio = CrearServicio(unidad);

        await Assert.ThrowsAsync<UsuarioAdministracionDuplicadoException>(() => servicio.CrearAsync(
            new CrearUsuario("0102030405", "Otro", "", "", "r_asistente", "otro", "ClaveTemporal2026!", false)));
    }

    [Fact]
    public async Task CrearRechazaUsernameDuplicadoSinDistinguirMayusculas()
    {
        UnidadDeTrabajoFalsa unidad = new();
        unidad.Usuarios.Sembrar(Cuenta(1, "0102030405", "admin", RolUsuario.Admin, presidente: true));
        UsuariosAdministracionService servicio = CrearServicio(unidad);

        await Assert.ThrowsAsync<UsuarioAdministracionDuplicadoException>(() => servicio.CrearAsync(
            new CrearUsuario("0102030406", "Otro", "", "", "r_asistente", "ADMIN", "ClaveTemporal2026!", false)));
    }

    [Fact]
    public async Task CrearRechazaRolNoPermitido()
    {
        UsuariosAdministracionService servicio = CrearServicio(new UnidadDeTrabajoFalsa());

        await Assert.ThrowsAsync<ArgumentException>(() => servicio.CrearAsync(
            new CrearUsuario("0102030405", "Usuario", "", "", "r_auditor", "auditor", "ClaveTemporal2026!", false)));
    }

    [Fact]
    public async Task CrearNoPermiteAsignarLaDesignacionPresidencial()
    {
        UsuariosAdministracionService servicio = CrearServicio(new UnidadDeTrabajoFalsa());

        var conflicto = await Assert.ThrowsAsync<ReglaAdministracionUsuariosException>(() => servicio.CrearAsync(
            new CrearUsuario("0102030405", "Usuario", "", "", "r_admin", "nuevo", "ClaveTemporal2026!", true)));

        Assert.Contains("transferencia siga pendiente", conflicto.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AdministradorNoPuedeDesactivarSuPropiaCuenta()
    {
        UnidadDeTrabajoFalsa unidad = new();
        unidad.Usuarios.Sembrar(Cuenta(1, "0102030405", "admin", RolUsuario.Admin));
        UsuariosAdministracionService servicio = CrearServicio(unidad);

        ReglaAdministracionUsuariosException excepcion = await Assert.ThrowsAsync<ReglaAdministracionUsuariosException>(
            () => servicio.ActualizarAsync(1, Solicitud(activo: false)));

        Assert.Contains("perfil propio", excepcion.Message, StringComparison.OrdinalIgnoreCase);
        Assert.True(unidad.Usuarios.Elementos.Single().Activo);
    }

    [Fact]
    public async Task DesactivarPresidenteSeRechazaMientrasLaTransferenciaSigaPendiente()
    {
        UnidadDeTrabajoFalsa unidad = new();
        unidad.Usuarios.Sembrar(Cuenta(1, "0102030405", "admin", RolUsuario.Admin, presidente: true));
        unidad.Usuarios.Sembrar(Cuenta(2, "0102030406", "admin2", RolUsuario.Admin));
        UsuariosAdministracionService servicio = CrearServicio(unidad);

        await Assert.ThrowsAsync<ReglaAdministracionUsuariosException>(() =>
            servicio.ActualizarAsync(1, Solicitud(activo: false)));

        Assert.True(unidad.Usuarios.Elementos[0].Activo);
        Assert.True(unidad.Usuarios.Elementos[0].EsPresidente);
        Assert.False(unidad.Usuarios.Elementos[1].EsPresidente);
    }

    [Fact]
    public async Task TransferirLaDesignacionSeRechazaMientrasSigaPendiente()
    {
        UnidadDeTrabajoFalsa unidad = new();
        unidad.Usuarios.Sembrar(Cuenta(1, "0102030405", "admin", RolUsuario.Admin, presidente: true));
        unidad.Usuarios.Sembrar(Cuenta(2, "0102030406", "admin2", RolUsuario.Admin));
        UsuariosAdministracionService servicio = CrearServicio(unidad);

        await Assert.ThrowsAsync<ReglaAdministracionUsuariosException>(() =>
            servicio.ActualizarAsync(2, Solicitud(esPresidente: true)));

        Assert.True(unidad.Usuarios.Elementos[0].EsPresidente);
        Assert.False(unidad.Usuarios.Elementos[1].EsPresidente);
        Assert.Single(unidad.Usuarios.Elementos, cuenta => cuenta.EsPresidente);
    }

    [Fact]
    public async Task TransferenciaPresidencialVerificaPasswordRevocaSesionYAuditaAtomicamente()
    {
        UnidadDeTrabajoFalsa unidad = new();
        Usuario presidente = Cuenta(1, "0102030405", "presidente", RolUsuario.Admin, presidente: true);
        presidente.DebeCambiarPassword = false;
        Usuario destinatario = Cuenta(2, "0102030406", "admin2", RolUsuario.Admin);
        destinatario.DebeCambiarPassword = false;
        unidad.Usuarios.Sembrar(presidente);
        unidad.Usuarios.Sembrar(destinatario);
        unidad.Sesiones.Sembrar(new SesionUsuario { IdUsuario = presidente.Id, TokenHash = "sesion", Estado = EstadoSesion.Activa });
        var servicio = new UsuariosAdministracionService(unidad, new ContextoUsuarioFalso(presidente),
            new ServicioPasswordFalso(), TimeProvider.System);

        UsuarioAdministrado nuevoPresidente = await servicio.TransferirPresidenciaAsync(
            new TransferenciaPresidencia(destinatario.Id, "ClaveSegura2026!"));

        Assert.False(presidente.EsPresidente);
        Assert.True(destinatario.EsPresidente);
        Assert.Equal(EstadoSesion.Revocada, Assert.Single(unidad.Sesiones.Elementos).Estado);
        Assert.Equal("PRESIDENCIA_TRANSFERIDA", Assert.Single(unidad.Auditoria.Elementos).Accion);
        Assert.DoesNotContain("ClaveSegura2026!", unidad.Auditoria.Elementos[0].DatosDespues, StringComparison.Ordinal);
        Assert.Equal(destinatario.Id, nuevoPresidente.Id);
        Assert.True(nuevoPresidente.EsPresidente);
    }

    [Fact]
    public async Task TransferenciaPresidencialAplicaBloqueoTrasFallosDePassword()
    {
        UnidadDeTrabajoFalsa unidad = new();
        Usuario presidente = Cuenta(1, "0102030405", "presidente", RolUsuario.Admin, presidente: true);
        presidente.DebeCambiarPassword = false;
        Usuario destinatario = Cuenta(2, "0102030406", "admin2", RolUsuario.Admin);
        destinatario.DebeCambiarPassword = false;
        unidad.Usuarios.Sembrar(presidente);
        unidad.Usuarios.Sembrar(destinatario);
        var servicio = new UsuariosAdministracionService(unidad, new ContextoUsuarioFalso(presidente),
            new ServicioPasswordFalso(), TimeProvider.System);

        for (int intento = 0; intento < 4; intento++)
        {
            await Assert.ThrowsAsync<ConfirmacionPresidencialFallidaException>(() =>
                servicio.TransferirPresidenciaAsync(new TransferenciaPresidencia(destinatario.Id, "incorrecta")));
        }
        Assert.Equal(4, presidente.IntentosFallidos);
        await Assert.ThrowsAsync<ConfirmacionPresidencialFallidaException>(() =>
            servicio.TransferirPresidenciaAsync(new TransferenciaPresidencia(destinatario.Id, "incorrecta")));
        Assert.NotNull(presidente.BloqueadoHasta);
        Assert.True(presidente.EsPresidente);
        Assert.False(destinatario.EsPresidente);
        Assert.Equal(5, unidad.Auditoria.Elementos.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AdministradorNoPuedeAsumirLaDesignacionPresidencial(bool directa)
    {
        UnidadDeTrabajoFalsa unidad = new();
        var actor = Cuenta(1, "0102030405", "admin", RolUsuario.Admin);
        var presidente = Cuenta(2, "0102030406", "presidente", RolUsuario.Admin, presidente: true);
        unidad.Usuarios.Sembrar(actor);
        unidad.Usuarios.Sembrar(presidente);
        UsuariosAdministracionService servicio = CrearServicio(unidad);

        await Assert.ThrowsAsync<ReglaAdministracionUsuariosException>(() => directa
            ? servicio.ActualizarAsync(actor.Id, Solicitud(esPresidente: true))
            : servicio.ActualizarAsync(presidente.Id, Solicitud(activo: false)));

        Assert.False(actor.EsPresidente);
        Assert.True(presidente.EsPresidente);
        Assert.True(presidente.Activo);
    }

    [Fact]
    public async Task ActivarSoloLecturaEnAsistenteYFiltrarUsuarios()
    {
        UnidadDeTrabajoFalsa unidad = new();
        unidad.Usuarios.Sembrar(Cuenta(1, "0102030405", "admin", RolUsuario.Admin, presidente: true));
        unidad.Usuarios.Sembrar(Cuenta(2, "0102030406", "asistente", RolUsuario.Asistente, nombres: "María Ayala"));
        UsuariosAdministracionService servicio = CrearServicio(unidad);

        UsuarioAdministrado actualizado = await servicio.ActualizarAsync(2, Solicitud(soloLectura: true));
        IReadOnlyList<UsuarioAdministrado> filtrados = await servicio.ListarAsync(new FiltroUsuarios("nombre", "r_asistente", true));

        Assert.True(actualizado.SoloLectura);
        Assert.Single(filtrados);
        Assert.Equal(2, filtrados[0].Id);
    }

    [Fact]
    public async Task RestablecerPasswordFuerzaCambioYRevocaSesionesActivas()
    {
        UnidadDeTrabajoFalsa unidad = new();
        unidad.Usuarios.Sembrar(Cuenta(1, "0102030405", "admin", RolUsuario.Admin, presidente: true));
        unidad.Usuarios.Sembrar(Cuenta(2, "0102030406", "asistente", RolUsuario.Asistente));
        unidad.Sesiones.Sembrar(new SesionUsuario { IdUsuario = 2, TokenHash = "hash", Estado = EstadoSesion.Activa });
        UsuariosAdministracionService servicio = CrearServicio(unidad);

        await servicio.RestablecerPasswordAsync(2, "ClaveTemporal2026!");

        Assert.Equal("hash-regenerado", unidad.Usuarios.Elementos[1].PasswordHash);
        Assert.True(unidad.Usuarios.Elementos[1].DebeCambiarPassword);
        Assert.Equal(EstadoSesion.Revocada, unidad.Sesiones.Elementos.Single().Estado);
    }

    [Fact]
    public async Task AsistenteNoPuedeListarUsuarios()
    {
        UnidadDeTrabajoFalsa unidad = new();
        Usuario asistente = Cuenta(2, "0102030406", "asistente", RolUsuario.Asistente);
        UsuariosAdministracionService servicio = new(
            unidad,
            new ContextoUsuarioFalso(asistente),
            new ServicioPasswordFalso(),
            TimeProvider.System);

        await Assert.ThrowsAsync<ReglaAdministracionUsuariosException>(
            () => servicio.ListarAsync(new FiltroUsuarios(null, null, null)));
    }

    private static UsuariosAdministracionService CrearServicio(UnidadDeTrabajoFalsa unidad)
    {
        Usuario? actor = unidad.Usuarios.Elementos.FirstOrDefault(u => u.Rol == RolUsuario.Admin);
        if (actor is null)
        {
            actor = Cuenta(99, "root", "root", RolUsuario.Admin, presidente: true);
            unidad.Usuarios.Sembrar(actor);
        }

        actor.DebeCambiarPassword = false;
        return new(unidad, new ContextoUsuarioFalso(actor), new ServicioPasswordFalso(), TimeProvider.System);
    }

    private static UnidadDeTrabajoFalsa CrearUnidadSinPresidente()
    {
        UnidadDeTrabajoFalsa unidad = new();
        unidad.Usuarios.Sembrar(Cuenta(1, "0102030405", "admin", RolUsuario.Admin));
        return unidad;
    }


    private static ActualizarUsuario Solicitud(
        bool activo = true,
        bool soloLectura = false,
        bool? esPresidente = null)
        => new("Nombre Actualizado", "0999999999", "Cargo", activo, soloLectura, esPresidente);

    private static Usuario Cuenta(
        int id,
        string cedula,
        string username,
        RolUsuario rol,
        bool presidente = false,
        string nombres = "Usuario Prueba")
        => new()
        {
            Id = id,
            Cedula = cedula,
            Username = username,
            Nombres = nombres,
            Telefono = "0999999999",
            Cargo = "Prueba",
            Rol = rol,
            PasswordHash = "hash",
            Activo = true,
            EsPresidente = presidente
        };

    private sealed class ContextoUsuarioFalso(Usuario usuario) : IContextoUsuario
    {
        public Usuario? Usuario { get; private set; } = usuario;

        public bool EstaAutenticado => Usuario is not null;

        public void Establecer(Usuario nuevo) => Usuario = nuevo;

        public void Limpiar() => Usuario = null;
    }
}
