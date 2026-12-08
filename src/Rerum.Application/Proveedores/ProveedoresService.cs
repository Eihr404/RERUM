using Rerum.Application.Abstractions;
using Rerum.Application.Catalogos;
using Rerum.Application.Operaciones;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Application.Proveedores;

public sealed record DatosProveedor(int Area, string Codigo, string Nombre, string Telefono,
    string? Correo, string? Descripcion, int? Entrega);

public sealed class ProveedoresService(IUnidadDeTrabajo unidad, IContextoUsuario identidad)
{
    public Task<PaginaCatalogo<Proveedor>> BuscarAsync(string? buscar, int? area, int pagina, int tamano, CancellationToken ct)
    {
        string texto = buscar?.Trim().ToUpperInvariant() ?? "";
        // EF traduce ToUpper y Contains a SQL.
#pragma warning disable CA1304, CA1311, CA1862
        return unidad.Proveedores.BuscarPaginaAsync(item => (area == null || item.IdAreaProveedor == area)
            && (item.Nombre.ToUpper().Contains(texto) || item.Codigo.ToUpper().Contains(texto)),
            items => items.OrderBy(item => item.Nombre).ThenBy(item => item.Id), pagina, tamano, ct);
#pragma warning restore CA1304, CA1311, CA1862
    }

    public Task<PaginaCatalogo<AreaProveedor>> AreasAsync(int pagina, int tamano, CancellationToken ct)
        => unidad.AreasProveedor.BuscarPaginaAsync(item => true,
            items => items.OrderBy(item => item.Nombre).ThenBy(item => item.Id), pagina, tamano, ct);

    public async Task<AreaProveedor> CrearAreaAsync(string nombre, CancellationToken ct)
    {
        nombre = CatalogosInventarioService.ValidarCampo(nombre, 60, "Nombre");
        return await EscribirAsync(async () =>
        {
            if (await unidad.AreasProveedor.ExisteAsync(item => item.Nombre == nombre, ct).ConfigureAwait(false))
            {
                throw new ConflictoOperacionException("El área ya existe.");
            }

            var area = new AreaProveedor { Nombre = nombre };
            await unidad.AreasProveedor.AgregarAsync(area, ct).ConfigureAwait(false);
            return area;
        }, ct).ConfigureAwait(false);
    }

    public async Task<Proveedor> GuardarAsync(int? id, DatosProveedor datos, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(datos);
        string codigo = CatalogosInventarioService.ValidarCampo(datos.Codigo, 13, "Codigo");
        string nombre = CatalogosInventarioService.ValidarCampo(datos.Nombre, 100, "Nombre");
        string telefono = CatalogosInventarioService.ValidarCampo(datos.Telefono, 20, "Telefono");
        int digitos = telefono.Count(char.IsAsciiDigit);
        if (digitos is < 7 or > 15 || telefono.TrimStart('+').Any(c => !char.IsAsciiDigit(c) && c is not (' ' or '-' or '(' or ')'))
            || telefono.Count(c => c == '+') > 1)
        {
            throw new CampoCatalogoInvalidoException("Telefono", "Ingrese un teléfono de 7 a 15 dígitos, con prefijo internacional opcional.");
        }

        string? correo = string.IsNullOrWhiteSpace(datos.Correo) ? null
            : CatalogosInventarioService.ValidarCampo(datos.Correo, 100, "CorreoContacto");
        if (correo is not null && (!System.Net.Mail.MailAddress.TryCreate(correo, out var direccion)
            || !string.Equals(correo, direccion.Address, StringComparison.Ordinal)))
        {
            throw new CampoCatalogoInvalidoException("CorreoContacto", "Ingrese un correo válido.");
        }

        if (datos.Entrega < 0)
        {
            throw new CampoCatalogoInvalidoException("LeadTimeDias", "Ingrese un plazo no negativo.");
        }

        return await EscribirAsync(async () =>
        {
            AreaProveedor area = await unidad.AreasProveedor.ObtenerPorIdAsync(datos.Area, ct).ConfigureAwait(false)
                ?? throw new CampoCatalogoInvalidoException("IdAreaProveedor", "Seleccione un área existente.");
            Proveedor item;
            if (id is int clave)
            {
                item = await unidad.Proveedores.ObtenerPorIdAsync(clave, ct).ConfigureAwait(false)
                    ?? throw new RecursoNoEncontradoException("El proveedor no existe.");
                if (!string.Equals(item.Codigo, codigo, StringComparison.Ordinal))
                {
                    throw new CampoCatalogoInvalidoException("Codigo", "Conserve el identificador del proveedor.");
                }
            }
            else
            {
                if (await unidad.Proveedores.ExisteCodigoAsync(codigo, ct).ConfigureAwait(false))
                {
                    throw new CodigoProveedorDuplicadoException();
                }

                item = new Proveedor { Codigo = codigo };
            }

            item.AreaProveedor = area;
            item.IdAreaProveedor = area.Id;
            item.Nombre = nombre;
            item.Telefono = telefono;
            item.CorreoContacto = correo;
            item.Descripcion = datos.Descripcion?.Trim();
            item.LeadTimeDias = datos.Entrega;
            item.Validar();
            if (id is null)
            {
                await unidad.Proveedores.AgregarAsync(item, ct).ConfigureAwait(false);
            }

            return item;
        }, ct).ConfigureAwait(false);
    }

    private async Task<T> EscribirAsync<T>(Func<Task<T>> operacion, CancellationToken ct)
    {
        await unidad.IniciarTransaccionAsync(ct).ConfigureAwait(false);
        try
        {
            await unidad.BloquearGestionUsuariosAsync(ct).ConfigureAwait(false);
            await Compras.OperadorCompras.ValidarAsync(unidad, identidad, ct).ConfigureAwait(false);
            await unidad.BloquearOperacionAsync("PROVEEDORES", 1, ct).ConfigureAwait(false);
            T resultado = await operacion().ConfigureAwait(false);
            await unidad.GuardarCambiosAsync(ct).ConfigureAwait(false);
            await unidad.ConfirmarTransaccionAsync(ct).ConfigureAwait(false);
            return resultado;
        }
        catch
        {
            await unidad.RevertirTransaccionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }
}

public sealed class CodigoProveedorDuplicadoException() : Exception("El código de proveedor ya existe.");
