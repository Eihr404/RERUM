using Rerum.Application.Abstractions;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Domain.ValueObjects;

namespace Rerum.Application.Operaciones;

public sealed class DocumentosOperacionesService(IUnidadDeTrabajo unidad, IContextoUsuario contexto,
    IAlmacenDocumental almacen, TimeProvider reloj)
{
    public async Task<ArchivoDocumental> DescargarAsync(bool prestamo, int operacion, int documento, CancellationToken ct)
    {
        var actor = AccesoOperaciones.Lectura(contexto);
        await ValidarOperacionAsync(prestamo, operacion, actor, ct).ConfigureAwait(false);
        var actual = await unidad.Documentos.ObtenerPorIdAsync(documento, ct).ConfigureAwait(false);
        if (actual is null || (prestamo ? actual.IdPrestamo : actual.IdMovimiento) != operacion)
        {
            throw new RecursoNoEncontradoException("El documento no existe.");
        }

        return await almacen.LeerAsync(actual.NombreArchivo, actual.Ruta.Valor, ct).ConfigureAwait(false);
    }

    public async Task<int> AdjuntarPrestamoAsync(int id, ArchivoDocumental archivo, CancellationToken ct)
    {
        ArchivoPreparado? preparado = null;
        bool confirmacionIniciada = false;
        await unidad.IniciarTransaccionAsync(ct).ConfigureAwait(false);
        try
        {
            await unidad.BloquearGestionUsuariosAsync(ct).ConfigureAwait(false);
            var sesion = AccesoOperaciones.Escritura(contexto);
            if (await unidad.Usuarios.ObtenerVigenteAsync(sesion.Id, ct).ConfigureAwait(false)
                is not { Activo: true, SoloLectura: false, DebeCambiarPassword: false } actor || sesion.Rol != actor.Rol)
            {
                throw new AccesoOperacionDenegadoException("Se requiere una sesión vigente.");
            }

            await unidad.BloquearOperacionAsync("PRESTAMO", id, ct).ConfigureAwait(false);
            await ValidarOperacionAsync(true, id, actor, ct).ConfigureAwait(false);
            preparado = await almacen.PrepararAsync(archivo, ct).ConfigureAwait(false);
            DateTimeOffset ahora = reloj.GetUtcNow();
            var documento = new Documento
            {
                IdPrestamo = id,
                IdAdmin = actor.Id,
                NombreArchivo = preparado.Nombre,
                Ruta = RutaDocumento.Crear(preparado.Ruta),
                FechaRegistro = ahora,
                FechaVerificacion = ahora
            };
            documento.Validar();
            await unidad.Documentos.AgregarAsync(documento, ct).ConfigureAwait(false);
            await unidad.GuardarCambiosAsync(ct).ConfigureAwait(false);
            confirmacionIniciada = true;
            await unidad.ConfirmarTransaccionAsync(ct).ConfigureAwait(false);
            return documento.Id;
        }
        catch
        {
            await unidad.RevertirTransaccionAsync(CancellationToken.None).ConfigureAwait(false);
            if (!confirmacionIniciada && preparado is not null)
            {
                almacen.Descartar(preparado);
            }

            throw;
        }
    }

    private async Task ValidarOperacionAsync(bool prestamo, int id, Usuario actor, CancellationToken ct)
    {
        int? solicitante = prestamo
            ? (await unidad.Prestamos.ObtenerPorIdAsync(id, ct).ConfigureAwait(false))?.IdAdmin
            : (await unidad.Movimientos.ObtenerPorIdAsync(id, ct).ConfigureAwait(false))?.IdAdmin;
        if (!solicitante.HasValue || (actor.Rol != RolUsuario.Admin && solicitante != actor.Id))
        {
            throw new RecursoNoEncontradoException("La operación no existe.");
        }
    }
}
