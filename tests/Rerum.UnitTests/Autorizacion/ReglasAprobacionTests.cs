using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Domain.Reglas;

namespace Rerum.UnitTests.Autorizacion;

public sealed class ReglasAprobacionTests
{
    [Fact]
    public void ValidarAprobadorAceptaAdministradorActivoConEscritura()
    {
        Usuario administrador = CrearAdministrador();

        ReglasAprobacion.ValidarAprobador(administrador);
    }

    [Fact]
    public void ValidarAprobadorRechazaAsistente()
    {
        Usuario asistente = new()
        {
            Rol = RolUsuario.Asistente
        };

        Assert.Throws<ReglaNegocioException>(() => ReglasAprobacion.ValidarAprobador(asistente));
    }

    [Fact]
    public void ValidarAprobadorRechazaAdministradorInactivo()
    {
        Usuario administrador = CrearAdministrador();
        administrador.Activo = false;

        Assert.Throws<ReglaNegocioException>(() => ReglasAprobacion.ValidarAprobador(administrador));
    }

    [Fact]
    public void ValidarAprobadorRechazaAdministradorEnSoloLectura()
    {
        Usuario administrador = CrearAdministrador();
        administrador.SoloLectura = true;

        Assert.Throws<ReglaNegocioException>(() => ReglasAprobacion.ValidarAprobador(administrador));
    }

    [Fact]
    public void ValidarPuedeCambiarHoraLimiteRechazaAdministradorNoPresidente()
    {
        Usuario administrador = CrearAdministrador();

        Assert.Throws<ReglaNegocioException>(
            () => ReglasAprobacion.ValidarPuedeCambiarHoraLimite(administrador));
    }

    [Fact]
    public void ValidarPuedeCambiarHoraLimiteRechazaPresidenteEnSoloLectura()
    {
        Usuario presidente = CrearAdministrador();
        presidente.EsPresidente = true;
        presidente.SoloLectura = true;

        Assert.Throws<ReglaNegocioException>(
            () => ReglasAprobacion.ValidarPuedeCambiarHoraLimite(presidente));
    }

    [Fact]
    public void ValidarOperacionesAdministrativasRechazaAsistente()
    {
        RolUsuario asistente = RolUsuario.Asistente;

        Assert.Throws<ReglaNegocioException>(() => ReglasAprobacion.ValidarCrearProducto(asistente));
        Assert.Throws<ReglaNegocioException>(() => ReglasAprobacion.ValidarComprar(asistente));
        Assert.Throws<ReglaNegocioException>(() => ReglasAprobacion.ValidarDarBaja(asistente));
        Assert.Throws<ReglaNegocioException>(() => ReglasAprobacion.ValidarGestionarUsuarios(asistente));
        Assert.Throws<ReglaNegocioException>(() => ReglasAprobacion.ValidarGestionarCatalogos(asistente));
        Assert.Throws<ReglaNegocioException>(() => ReglasAprobacion.ValidarGestionarProveedores(asistente));
        Assert.Throws<ReglaNegocioException>(() => ReglasAprobacion.ValidarRespaldos(asistente));
        Assert.Throws<ReglaNegocioException>(() => ReglasAprobacion.ValidarImportacion(asistente));
    }

    private static Usuario CrearAdministrador() => new()
    {
        Rol = RolUsuario.Admin,
        Activo = true,
        SoloLectura = false
    };
}
