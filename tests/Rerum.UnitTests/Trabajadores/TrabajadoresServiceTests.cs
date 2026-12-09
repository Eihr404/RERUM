using Rerum.Application.Abstractions;
using Rerum.Application.Trabajadores;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.UnitTests.Autenticacion;

namespace Rerum.UnitTests.Trabajadores;

public sealed class TrabajadoresServiceTests
{
    [Fact]
    public async Task CrearNormalizaIdentificacionYDevuelveNombreDelArea()
    {
        UnidadDeTrabajoFalsa unidad = UnidadConArea();
        TrabajadoresService servicio = CrearServicio(unidad);

        TrabajadorDetalle creado = await servicio.CrearAsync(
            new GuardarTrabajador(1, " 17 1234 5678 ", "  Juan Pérez ", " 0991234567 ", true));

        Assert.Equal("1712345678", creado.Identificacion);
        Assert.Equal("Juan Pérez", creado.Nombres);
        Assert.Equal("0991234567", creado.Contacto);
        Assert.Equal("Jardinería", creado.AreaTrabajo);
        Assert.Single(unidad.Trabajadores.Elementos);
        Assert.Equal(1, unidad.Guardados);
    }

    [Fact]
    public async Task CrearAceptaPasaporteConLetrasEnMayusculas()
    {
        TrabajadoresService servicio = CrearServicio(UnidadConArea());

        TrabajadorDetalle creado = await servicio.CrearAsync(
            new GuardarTrabajador(1, "ab-123456", "María Torres", "0990000000", true));

        Assert.Equal("AB-123456", creado.Identificacion);
    }

    [Fact]
    public async Task CrearRechazaIdentificacionDuplicadaSinDistinguirMayusculas()
    {
        UnidadDeTrabajoFalsa unidad = UnidadConArea();
        unidad.Trabajadores.Sembrar(NuevoTrabajador(1, "AB-123456"));
        TrabajadoresService servicio = CrearServicio(unidad);

        await Assert.ThrowsAsync<TrabajadorDuplicadoException>(() => servicio.CrearAsync(
            new GuardarTrabajador(1, "ab-123456", "Otro", "0990000000", true)));
        Assert.Equal(0, unidad.Guardados);
    }

    [Fact]
    public async Task CrearRechazaAreaInexistente()
    {
        TrabajadoresService servicio = CrearServicio(UnidadConArea());

        await Assert.ThrowsAsync<ArgumentException>(() => servicio.CrearAsync(
            new GuardarTrabajador(99, "1712345678", "Juan", "0990000000", true)));
    }

    [Fact]
    public async Task CrearRechazaIdentificacionConCaracteresNoPermitidos()
    {
        TrabajadoresService servicio = CrearServicio(UnidadConArea());

        await Assert.ThrowsAsync<ArgumentException>(() => servicio.CrearAsync(
            new GuardarTrabajador(1, "1712345678;--", "Juan", "0990000000", true)));
    }

    [Fact]
    public async Task CrearRechazaNombresVacios()
    {
        TrabajadoresService servicio = CrearServicio(UnidadConArea());

        await Assert.ThrowsAsync<ArgumentException>(() => servicio.CrearAsync(
            new GuardarTrabajador(1, "1712345678", "   ", "0990000000", true)));
    }

    [Fact]
    public async Task CrearRechazaIdentificacionMayorA20Caracteres()
    {
        TrabajadoresService servicio = CrearServicio(UnidadConArea());

        await Assert.ThrowsAsync<ArgumentException>(() => servicio.CrearAsync(
            new GuardarTrabajador(1, new string('1', 21), "Juan", "0990000000", true)));
    }

    [Fact]
    public async Task AsistenteNoPuedeCrearTrabajadores()
    {
        UnidadDeTrabajoFalsa unidad = UnidadConArea();
        TrabajadoresService servicio = CrearServicio(unidad, Cuenta(RolUsuario.Asistente));

        await Assert.ThrowsAsync<TrabajadoresAccesoDenegadoException>(() => servicio.CrearAsync(
            new GuardarTrabajador(1, "1712345678", "Juan", "0990000000", true)));
        Assert.Empty(unidad.Trabajadores.Elementos);
    }

    [Fact]
    public async Task AdministradorSoloLecturaNoPuedeCrearTrabajadores()
    {
        TrabajadoresService servicio = CrearServicio(UnidadConArea(), Cuenta(RolUsuario.Admin, soloLectura: true));

        await Assert.ThrowsAsync<TrabajadoresAccesoDenegadoException>(() => servicio.CrearAsync(
            new GuardarTrabajador(1, "1712345678", "Juan", "0990000000", true)));
    }

    [Fact]
    public async Task AsistentePuedeListarConFiltros()
    {
        UnidadDeTrabajoFalsa unidad = UnidadConArea();
        unidad.AreasTrabajo.Sembrar(new AreaTrabajo { Id = 2, Nombre = "Limpieza" });
        unidad.Trabajadores.Sembrar(NuevoTrabajador(1, "1711111111", "Ana Ruiz", idArea: 1));
        unidad.Trabajadores.Sembrar(NuevoTrabajador(2, "1722222222", "Ana López", idArea: 2));
        unidad.Trabajadores.Sembrar(NuevoTrabajador(3, "1733333333", "Ana Mora", idArea: 1, activo: false));
        TrabajadoresService servicio = CrearServicio(unidad, Cuenta(RolUsuario.Asistente));

        IReadOnlyList<TrabajadorDetalle> resultado = await servicio.ListarAsync(
            new FiltroTrabajadores("ana", 1, true));

        TrabajadorDetalle unico = Assert.Single(resultado);
        Assert.Equal("Ana Ruiz", unico.Nombres);
        Assert.Equal("Jardinería", unico.AreaTrabajo);
    }

    [Fact]
    public async Task ListarBuscaTambienPorIdentificacion()
    {
        UnidadDeTrabajoFalsa unidad = UnidadConArea();
        unidad.Trabajadores.Sembrar(NuevoTrabajador(1, "1711111111", "Ana Ruiz"));
        unidad.Trabajadores.Sembrar(NuevoTrabajador(2, "1722222222", "Luis Mena"));
        TrabajadoresService servicio = CrearServicio(unidad);

        IReadOnlyList<TrabajadorDetalle> resultado = await servicio.ListarAsync(
            new FiltroTrabajadores("17222", null, null));

        Assert.Equal("Luis Mena", Assert.Single(resultado).Nombres);
    }

    [Fact]
    public async Task ActualizarConservaSuPropiaIdentificacionYDesactiva()
    {
        UnidadDeTrabajoFalsa unidad = UnidadConArea();
        unidad.Trabajadores.Sembrar(NuevoTrabajador(1, "1711111111", "Ana Ruiz"));
        TrabajadoresService servicio = CrearServicio(unidad);

        TrabajadorDetalle actualizado = await servicio.ActualizarAsync(
            1, new GuardarTrabajador(1, "1711111111", "Ana Ruiz Vega", "0998887777", false));

        Assert.False(actualizado.Activo);
        Assert.Equal("Ana Ruiz Vega", unidad.Trabajadores.Elementos.Single().Nombres);
        Assert.Equal(1, unidad.Guardados);
    }

    [Fact]
    public async Task ActualizarRechazaIdentificacionDeOtroTrabajador()
    {
        UnidadDeTrabajoFalsa unidad = UnidadConArea();
        unidad.Trabajadores.Sembrar(NuevoTrabajador(1, "1711111111", "Ana Ruiz"));
        unidad.Trabajadores.Sembrar(NuevoTrabajador(2, "1722222222", "Luis Mena"));
        TrabajadoresService servicio = CrearServicio(unidad);

        await Assert.ThrowsAsync<TrabajadorDuplicadoException>(() => servicio.ActualizarAsync(
            2, new GuardarTrabajador(1, "1711111111", "Luis Mena", "0990000000", true)));
        Assert.Equal("1722222222", unidad.Trabajadores.Elementos[1].Identificacion);
    }

    [Fact]
    public async Task ActualizarTrabajadorInexistenteLanzaNoEncontrado()
    {
        TrabajadoresService servicio = CrearServicio(UnidadConArea());

        await Assert.ThrowsAsync<TrabajadorNoEncontradoException>(() => servicio.ActualizarAsync(
            7, new GuardarTrabajador(1, "1711111111", "Ana", "0990000000", true)));
    }

    [Fact]
    public async Task CrearAreaRechazaNombreDuplicadoSinDistinguirMayusculas()
    {
        TrabajadoresService servicio = CrearServicio(UnidadConArea());

        await Assert.ThrowsAsync<TrabajadorDuplicadoException>(() => servicio.CrearAreaAsync(" JARDINERÍA "));
    }

    [Fact]
    public async Task CrearAreaYRenombrarla()
    {
        UnidadDeTrabajoFalsa unidad = new();
        TrabajadoresService servicio = CrearServicio(unidad);

        AreaTrabajoDetalle creada = await servicio.CrearAreaAsync("  Guardianía ");
        AreaTrabajoDetalle renombrada = await servicio.RenombrarAreaAsync(creada.Id, "Seguridad");

        Assert.Equal("Seguridad", renombrada.Nombre);
        Assert.Equal("Seguridad", unidad.AreasTrabajo.Elementos.Single().Nombre);
    }

    [Fact]
    public async Task EliminarAreaConTrabajadoresSeRechaza()
    {
        UnidadDeTrabajoFalsa unidad = UnidadConArea();
        unidad.Trabajadores.Sembrar(NuevoTrabajador(1, "1711111111", "Ana Ruiz", activo: false));
        TrabajadoresService servicio = CrearServicio(unidad);

        var conflicto = await Assert.ThrowsAsync<ReglaTrabajadoresException>(() => servicio.EliminarAreaAsync(1));
        Assert.Equal("No se puede eliminar esta área porque tiene trabajadores asociados. Reasigne los trabajadores a otra área antes de eliminarla.", conflicto.Message);
        Assert.Single(unidad.AreasTrabajo.Elementos);
    }

    [Fact]
    public async Task EliminarAreaSinTrabajadoresLaQuita()
    {
        UnidadDeTrabajoFalsa unidad = UnidadConArea();
        TrabajadoresService servicio = CrearServicio(unidad);

        await servicio.EliminarAreaAsync(1);

        Assert.Empty(unidad.AreasTrabajo.Elementos);
        Assert.Equal(1, unidad.Guardados);
    }

    [Fact]
    public async Task AsistenteNoPuedeEliminarAreas()
    {
        UnidadDeTrabajoFalsa unidad = UnidadConArea();
        TrabajadoresService servicio = CrearServicio(unidad, Cuenta(RolUsuario.Asistente));

        await Assert.ThrowsAsync<TrabajadoresAccesoDenegadoException>(() => servicio.EliminarAreaAsync(1));
        Assert.Single(unidad.AreasTrabajo.Elementos);
    }

    private static UnidadDeTrabajoFalsa UnidadConArea()
    {
        UnidadDeTrabajoFalsa unidad = new();
        unidad.AreasTrabajo.Sembrar(new AreaTrabajo { Id = 1, Nombre = "Jardinería" });
        return unidad;
    }

    private static TrabajadoresService CrearServicio(UnidadDeTrabajoFalsa unidad, Usuario? usuario = null)
        => new(unidad, new ContextoUsuarioFalso(usuario ?? Cuenta(RolUsuario.Admin)));

    private static Trabajador NuevoTrabajador(
        int id,
        string identificacion,
        string nombres = "Trabajador Prueba",
        int idArea = 1,
        bool activo = true)
        => new()
        {
            Id = id,
            IdAreaTrabajo = idArea,
            Identificacion = identificacion,
            Nombres = nombres,
            Contacto = "0990000000",
            Activo = activo
        };

    private static Usuario Cuenta(RolUsuario rol, bool soloLectura = false)
        => new()
        {
            Id = 99,
            Cedula = "0102030499",
            Username = rol == RolUsuario.Admin ? "admin" : "asistente",
            Nombres = "Usuario Prueba",
            Rol = rol,
            PasswordHash = "hash",
            Activo = true,
            SoloLectura = soloLectura
        };

    private sealed class ContextoUsuarioFalso(Usuario usuario) : IContextoUsuario
    {
        public Usuario? Usuario { get; private set; } = usuario;

        public bool EstaAutenticado => Usuario is not null;

        public void Establecer(Usuario nuevo) => Usuario = nuevo;

        public void Limpiar() => Usuario = null;
    }
}
