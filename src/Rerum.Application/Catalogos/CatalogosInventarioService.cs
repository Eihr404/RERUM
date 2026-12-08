using System.Globalization;
using System.Linq.Expressions;
using System.Text.Json;
using Rerum.Application.Abstractions;
using Rerum.Application.Auditorias;
using Rerum.Application.Operaciones;
using Rerum.Domain.Entidades;

namespace Rerum.Application.Catalogos;

public sealed class CatalogosInventarioService(IUnidadDeTrabajo unidad, IContextoAuditoria auditoria, TimeProvider reloj)
{
    internal const string ClaveBloqueo = "CATALOGOS_INVENTARIO";

    // Npgsql translates upper and Contains to SQL. The StringComparison overload is not translated.
#pragma warning disable CA1304, CA1311, CA1862
    public Task<PaginaCatalogo<CategoriaArea>> CategoriasAsync(string? buscar, int pagina, int tamano, CancellationToken ct)
    {
        string filtro = NormalizarBusqueda(buscar);
        return unidad.CategoriasArea.BuscarPaginaAsync(
            item => item.NombreArea.ToUpper().Contains(filtro) || item.CodigoPrefijo.ToUpper().Contains(filtro),
            items => items.OrderBy(item => item.NombreArea).ThenBy(item => item.CodigoPrefijo).ThenBy(item => item.Id),
            pagina, tamano, ct);
    }

    public Task<PaginaCatalogo<Medida>> MedidasAsync(string? buscar, int pagina, int tamano, CancellationToken ct)
    {
        string filtro = NormalizarBusqueda(buscar);
        return unidad.Medidas.BuscarPaginaAsync(item => item.Nombre.ToUpper().Contains(filtro),
            items => items.OrderBy(item => item.Nombre).ThenBy(item => item.Id), pagina, tamano, ct);
    }

    public Task<PaginaCatalogo<Talla>> TallasAsync(string? buscar, int pagina, int tamano, CancellationToken ct)
    {
        string filtro = NormalizarBusqueda(buscar);
        return unidad.Tallas.BuscarPaginaAsync(item => item.Nombre.ToUpper().Contains(filtro),
            items => items.OrderBy(item => item.Nombre).ThenBy(item => item.Id), pagina, tamano, ct);
    }

#pragma warning restore CA1304, CA1311, CA1862

    public Task<CategoriaArea> GuardarCategoriaAsync(int? id, string nombre, string prefijo, CancellationToken ct)
    {
        nombre = ValidarCampo(nombre, 100, "NombreArea");
        prefijo = ValidarCampo(prefijo, 10, "CodigoPrefijo");
        return GuardarAsync(unidad.CategoriasArea, id,
            item => item.Id != id && item.NombreArea == nombre && item.CodigoPrefijo == prefijo,
            (item, clave) => { item.Id = clave; item.NombreArea = nombre; item.CodigoPrefijo = prefijo; },
            (clave, token) => unidad.CategoriasArea.EditarCatalogoAsync(clave, nombre, prefijo, token),
            item => new { item.NombreArea, item.CodigoPrefijo }, "categoria_area", ct);
    }

    public Task<Medida> GuardarMedidaAsync(int? id, string nombre, CancellationToken ct)
    {
        nombre = ValidarCampo(nombre, 50, "Nombre");
        return GuardarAsync(unidad.Medidas, id, item => item.Id != id && item.Nombre == nombre,
            (item, clave) => { item.Id = clave; item.Nombre = nombre; },
            (clave, token) => unidad.Medidas.EditarCatalogoAsync(clave, nombre, token),
            item => new { item.Nombre }, "medida", ct);
    }

    public Task<Talla> GuardarTallaAsync(int? id, string nombre, CancellationToken ct)
    {
        nombre = ValidarCampo(nombre, 40, "Nombre");
        return GuardarAsync(unidad.Tallas, id, item => item.Id != id && item.Nombre == nombre,
            (item, clave) => { item.Id = clave; item.Nombre = nombre; },
            (clave, token) => unidad.Tallas.EditarCatalogoAsync(clave, nombre, token),
            item => new { item.Nombre }, "talla", ct);
    }

    private async Task<T> GuardarAsync<T>(IRepositorio<T, int> repositorio, int? id,
        Expression<Func<T, bool>> duplicado, Action<T, int> aplicar,
        Func<int, CancellationToken, Task<int>> editar, Func<T, object> datosAuditoria,
        string tabla, CancellationToken ct) where T : class, new()
    {
        await unidad.IniciarTransaccionAsync(ct).ConfigureAwait(false);
        try
        {
            await unidad.BloquearOperacionAsync(ClaveBloqueo, 1, ct).ConfigureAwait(false);
            T? anterior = null;
            if (id is int clave)
            {
                anterior = await repositorio.ObtenerPorIdAsync(clave, ct).ConfigureAwait(false)
                    ?? throw new RecursoNoEncontradoException("El registro del catálogo no existe.");
            }

            if (await repositorio.ExisteAsync(duplicado, ct).ConfigureAwait(false))
            {
                throw new ConflictoOperacionException("Ya existe un registro con esos datos.");
            }

            T item = new();
            aplicar(item, id ?? 0);
            if (anterior is null)
            {
                await repositorio.AgregarAsync(item, ct).ConfigureAwait(false);
            }
            else
            {
                string antes = JsonSerializer.Serialize(datosAuditoria(anterior));
                string despues = JsonSerializer.Serialize(datosAuditoria(item));
                if (!string.Equals(antes, despues, StringComparison.Ordinal))
                {
                    // Existing EF alternate keys are immutable to change tracking.
                    // The repository updates the catalog fields only, preserving all FK identifiers.
                    if (await editar(id!.Value, ct).ConfigureAwait(false) == 0)
                    {
                        throw new RecursoNoEncontradoException("El registro del catálogo no existe.");
                    }

                    await unidad.Auditoria.AgregarAsync(new Auditoria
                    {
                        Accion = "ACTUALIZAR",
                        Entidad = tabla,
                        IdEntidad = id.Value.ToString(CultureInfo.InvariantCulture),
                        IdUsuario = auditoria.IdUsuario,
                        DireccionIp = auditoria.DireccionIp,
                        Equipo = auditoria.Equipo,
                        FechaHora = reloj.GetUtcNow(),
                        DatosAntes = ProteccionAuditoria.Minimizar(antes),
                        DatosDespues = ProteccionAuditoria.Minimizar(despues)
                    }, ct).ConfigureAwait(false);
                }
            }

            await unidad.GuardarCambiosAsync(ct).ConfigureAwait(false);
            await unidad.ConfirmarTransaccionAsync(ct).ConfigureAwait(false);
            return item;
        }
        catch
        {
            await unidad.RevertirTransaccionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    internal static string ValidarCampo(string? valor, int maximo, string campo)
    {
        string texto = valor?.Trim() ?? string.Empty;
        if (texto.Length == 0 || texto.Length > maximo || texto.Any(char.IsControl))
        {
            throw new CampoCatalogoInvalidoException(campo, $"Ingrese un valor de 1 a {maximo} caracteres sin caracteres de control.");
        }

        return texto;
    }

    private static string NormalizarBusqueda(string? buscar)
        => string.IsNullOrWhiteSpace(buscar) ? string.Empty : ValidarCampo(buscar, 100, "Buscar").ToUpperInvariant();
}

public sealed class CampoCatalogoInvalidoException(string campo, string mensaje) : Exception(mensaje)
{
    public string Campo { get; } = campo;
}
