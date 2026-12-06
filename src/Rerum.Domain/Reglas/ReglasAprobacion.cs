using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Domain.Reglas;

/// <summary>
/// Reglas de autorización que no dependen de la infraestructura. La API debe
/// aplicarlas antes de ejecutar cualquier escritura.
/// </summary>
public static class ReglasAprobacion
{
    /// <summary>Un asistente deja sus operaciones pendientes; un administrador las aprueba al registrarlas.</summary>
    public static EstadoAprobacion EstadoInicial(RolUsuario rol) =>
        rol == RolUsuario.Asistente ? EstadoAprobacion.Pendiente : EstadoAprobacion.Aprobada;

    /// <summary>El administrador que registra la operación queda como autorizador; el asistente no.</summary>
    public static int? AutorizadorInicial(RolUsuario rol, int idUsuario) =>
        rol == RolUsuario.Admin ? idUsuario : null;

    public static bool RequiereAprobacion(RolUsuario rol) => rol == RolUsuario.Asistente;

    public static void ValidarPuedeEscribir(Usuario usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);

        if (!usuario.Activo)
        {
            throw new ReglaNegocioException("La cuenta está inactiva y no puede modificar datos.");
        }

        if (usuario.SoloLectura)
        {
            throw new ReglaNegocioException("La cuenta está en modo de solo lectura y no puede modificar datos.");
        }
    }

    public static void ValidarPuedeCambiarHoraLimite(Usuario usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);

        ValidarPuedeEscribir(usuario);

        if (!usuario.EsPresidente)
        {
            throw new ReglaNegocioException("Solo la cuenta del presidente puede cambiar la hora límite de préstamo.");
        }
    }

    public static void ValidarCrearProducto(RolUsuario rol)
    {
        if (rol != RolUsuario.Admin)
        {
            throw new ReglaNegocioException("Solo un administrador puede crear productos.");
        }
    }

    public static void ValidarComprar(RolUsuario rol)
    {
        if (rol != RolUsuario.Admin)
        {
            throw new ReglaNegocioException("Un asistente no puede registrar compras.");
        }
    }

    public static void ValidarDarBaja(RolUsuario rol)
    {
        if (rol != RolUsuario.Admin)
        {
            throw new ReglaNegocioException("Un asistente no puede dar de baja productos.");
        }
    }

    public static void ValidarGestionarUsuarios(RolUsuario rol)
    {
        if (rol != RolUsuario.Admin)
        {
            throw new ReglaNegocioException("Solo un administrador puede gestionar usuarios.");
        }
    }

    public static void ValidarGestionarCatalogos(RolUsuario rol)
    {
        if (rol != RolUsuario.Admin)
        {
            throw new ReglaNegocioException("Solo un administrador puede gestionar categorías y áreas.");
        }
    }

    public static void ValidarGestionarProveedores(RolUsuario rol)
    {
        if (rol != RolUsuario.Admin)
        {
            throw new ReglaNegocioException("Solo un administrador puede gestionar proveedores.");
        }
    }

    public static void ValidarRespaldos(RolUsuario rol)
    {
        if (rol != RolUsuario.Admin)
        {
            throw new ReglaNegocioException("Solo un administrador puede gestionar respaldos.");
        }
    }

    public static void ValidarImportacion(RolUsuario rol)
    {
        if (rol != RolUsuario.Admin)
        {
            throw new ReglaNegocioException("Solo un administrador puede importar desde Excel.");
        }
    }

    /// <summary>
    /// El asistente puede reponer stock de un producto existente, pero nunca
    /// puede crear productos ni registrar una compra.
    /// </summary>
    public static void ValidarReposicion(RolUsuario rol, bool productoExistente)
    {
        if (rol == RolUsuario.Asistente && !productoExistente)
        {
            throw new ReglaNegocioException(
                "Un asistente solo puede reponer stock de productos existentes; no puede crear productos.");
        }
    }

    public static void ValidarAprobador(Usuario usuario)
    {
        ArgumentNullException.ThrowIfNull(usuario);

        ValidarPuedeEscribir(usuario);

        if (usuario.Rol != RolUsuario.Admin)
        {
            throw new ReglaNegocioException("Solo un administrador puede aprobar o rechazar solicitudes.");
        }
    }
}
