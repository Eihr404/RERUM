using Rerum.Application.Abstractions;
using Rerum.Application.Operaciones;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Application.Compras;

internal static class OperadorCompras
{
    internal static async Task<Usuario> ValidarAsync(IUnidadDeTrabajo unidad, IContextoUsuario identidad, CancellationToken ct)
    {
        if (identidad.Usuario is not { Activo: true, Rol: RolUsuario.Admin, SoloLectura: false, DebeCambiarPassword: false } actor
            || await unidad.Usuarios.ObtenerVigenteAsync(actor.Id, ct).ConfigureAwait(false)
                is not { Activo: true, Rol: RolUsuario.Admin, SoloLectura: false, DebeCambiarPassword: false } vigente)
        {
            throw new AccesoOperacionDenegadoException("Se requiere un administrador con permiso de escritura.");
        }

        return vigente;
    }
}
