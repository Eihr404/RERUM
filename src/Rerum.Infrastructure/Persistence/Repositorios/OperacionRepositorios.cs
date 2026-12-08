using Microsoft.EntityFrameworkCore;
using Rerum.Application.Abstractions;
using Rerum.Application.Movimientos;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Infrastructure.Persistence.Repositorios;

/// <summary>Repositorio de compras.</summary>
public sealed class CompraRepositorio : Repositorio<Compra, int>, ICompraRepositorio
{
    public CompraRepositorio(RerumDbContext contexto)
        : base(contexto)
    {
    }

    protected override IQueryable<Compra> ConsultaPaginada
        => Consultar().AsNoTracking().Include(item => item.Proveedor);

    public async Task<Compra?> ObtenerConDetallesAsync(
        int id,
        CancellationToken cancellationToken = default)
        => await Consultar()
            .Include(compra => compra.Proveedor)
            .Include(compra => compra.Detalles).ThenInclude(detalle => detalle.Producto)
            .FirstOrDefaultAsync(compra => compra.Id == id, cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<Compra>> ListarPendientesAsync(
        CancellationToken cancellationToken = default)
        => await Consultar()
            .Where(compra => compra.Estado == EstadoCompra.Pendiente)
            .Include(compra => compra.Detalles)
            .OrderBy(compra => compra.FechaHoraSolicitud)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
}

/// <summary>Repositorio de movimientos.</summary>
public sealed class MovimientoRepositorio : Repositorio<Movimiento, int>, IMovimientoRepositorio
{
    public MovimientoRepositorio(RerumDbContext contexto)
        : base(contexto)
    {
    }

    public async Task<(IReadOnlyList<Movimiento> Elementos, int Total)> BuscarAsync(FiltroMovimiento filtro, CancellationToken ct)
    {
        var consulta = Consultar().AsNoTracking();
        if (filtro.Actor > 0)
        {
            consulta = consulta.Where(item => item.IdAdmin == filtro.Actor);
        }

        if (filtro.Tipo is { } tipo)
        {
            consulta = consulta.Where(item => item.Tipo == tipo);
        }

        if (filtro.Estado is { } estado)
        {
            consulta = consulta.Where(item => item.EstadoAprobacion == estado);
        }

        if (filtro.Trabajador is { } trabajador)
        {
            consulta = consulta.Where(item => item.IdTrabajador == trabajador);
        }

        if (filtro.Desde is { } desde)
        {
            consulta = consulta.Where(item => item.FechaHora >= desde);
        }

        if (filtro.Hasta is { } hasta)
        {
            consulta = consulta.Where(item => item.FechaHora < hasta);
        }

        if (filtro.Producto is { Length: > 0 } codigo)
        {
            consulta = consulta.Where(item => item.Detalles.Any(linea => linea.CodigoBarras == codigo));
        }

        if (filtro.Buscar is { Length: > 0 } buscar)
        {
            if (int.TryParse(buscar, out int id))
            {
                consulta = consulta.Where(item => item.Id == id || item.Detalles.Any(linea => linea.CodigoBarras == buscar));
            }
            else
            {
                string patron = buscar.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal);
                consulta = consulta.Where(item => item.Detalles.Any(linea => linea.CodigoBarras == buscar
                    || EF.Functions.ILike(linea.Producto!.Nombre, "%" + patron + "%")));
            }
        }

        int total = await consulta.CountAsync(ct).ConfigureAwait(false);
        var pagina = await consulta.OrderByDescending(item => item.FechaHora).ThenByDescending(item => item.Id)
            .Skip((filtro.Pagina - 1) * filtro.Tamano).Take(filtro.Tamano)
            .Include(item => item.Trabajador).Include(item => item.Admin).Include(item => item.Autoriza)
            .ToListAsync(ct).ConfigureAwait(false);
        return (pagina, total);
    }

    public async Task<Movimiento?> ObtenerConDetallesAsync(
        int id,
        CancellationToken cancellationToken = default)
        => await Consultar()
            .Include(movimiento => movimiento.Detalles).ThenInclude(detalle => detalle.Producto)
            .Include(movimiento => movimiento.Trabajador).Include(movimiento => movimiento.Admin).Include(movimiento => movimiento.Autoriza)
            .FirstOrDefaultAsync(movimiento => movimiento.Id == id, cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<Movimiento>> ListarPendientesAsync(
        CancellationToken cancellationToken = default)
        => await Consultar()
            .Where(movimiento => movimiento.EstadoAprobacion == EstadoAprobacion.Pendiente)
            .Include(movimiento => movimiento.Detalles)
            .OrderBy(movimiento => movimiento.FechaHoraSolicitud)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
}

/// <summary>Repositorio de préstamos.</summary>
public sealed class PrestamoRepositorio : Repositorio<Prestamo, int>, IPrestamoRepositorio
{
    public PrestamoRepositorio(RerumDbContext contexto)
        : base(contexto)
    {
    }

    public async Task<Prestamo?> ObtenerConDetallesAsync(
        int id,
        CancellationToken cancellationToken = default)
        => await Consultar()
            .Include(prestamo => prestamo.Detalles)
            .Include(prestamo => prestamo.Estado)
            .FirstOrDefaultAsync(prestamo => prestamo.Id == id, cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<Prestamo>> ListarPendientesAsync(
        CancellationToken cancellationToken = default)
        => await Consultar()
            .Where(prestamo => prestamo.EstadoAprobacion == EstadoAprobacion.Pendiente)
            .Include(prestamo => prestamo.Detalles)
            .OrderBy(prestamo => prestamo.FechaHoraSolicitud)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<Prestamo>> ListarAtrasadosAsync(
        DateTimeOffset ahora,
        CancellationToken cancellationToken = default)
        => await Consultar()
            .Where(prestamo => prestamo.FechaHoraDevolucion == null
                && prestamo.FechaHoraLimite < ahora)
            .Include(prestamo => prestamo.Detalles)
            .OrderBy(prestamo => prestamo.FechaHoraLimite)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<Prestamo>> ListarConDetallesAsync(
        CancellationToken cancellationToken = default)
        => await Consultar()
            .Include(prestamo => prestamo.Detalles)
            .OrderByDescending(prestamo => prestamo.FechaHoraSolicitud)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<Prestamo?> ObtenerAbiertoPorProductoAsync(
        string codigoBarras,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigoBarras);

        return await Consultar()
            .Include(prestamo => prestamo.Detalles)
            .Include(prestamo => prestamo.Estado)
            .Where(prestamo => prestamo.EstadoAprobacion == EstadoAprobacion.Aprobada
                && prestamo.FechaHoraDevolucion == null
                && prestamo.Estado!.Codigo != EstadoPrestamoCodigo.Finalizado
                && prestamo.Detalles.Any(detalle => detalle.CodigoBarras == codigoBarras))
            .OrderByDescending(prestamo => prestamo.FechaHoraSalida)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}

/// <summary>Repositorio de bajas.</summary>
public sealed class BajaRepositorio : Repositorio<Baja, int>, IBajaRepositorio
{
    public BajaRepositorio(RerumDbContext contexto)
        : base(contexto)
    {
    }

    public async Task<IReadOnlyList<Baja>> ListarPendientesAsync(
        CancellationToken cancellationToken = default)
        => await Consultar()
            .Where(baja => baja.EstadoAprobacion == EstadoAprobacion.Pendiente)
            .OrderBy(baja => baja.FechaHoraSolicitud)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
}

/// <summary>Repositorio de documentos guardados por ruta.</summary>
public sealed class DocumentoRepositorio : Repositorio<Documento, int>, IDocumentoRepositorio
{
    public DocumentoRepositorio(RerumDbContext contexto)
        : base(contexto)
    {
    }

    public async Task<IReadOnlyList<Documento>> ListarPorMovimientoAsync(
        int idMovimiento,
        CancellationToken cancellationToken = default)
        => await Consultar()
            .Where(documento => documento.IdMovimiento == idMovimiento)
            .OrderByDescending(documento => documento.FechaRegistro)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<Documento>> ListarPorPrestamoAsync(
        int idPrestamo,
        CancellationToken cancellationToken = default)
        => await Consultar()
            .Where(documento => documento.IdPrestamo == idPrestamo)
            .OrderByDescending(documento => documento.FechaRegistro)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
}

/// <summary>Repositorio de respaldos.</summary>
public sealed class RespaldoRepositorio : Repositorio<Respaldo, int>, IRespaldoRepositorio
{
    public RespaldoRepositorio(RerumDbContext contexto)
        : base(contexto)
    {
    }

    public async Task<int> ObtenerUltimoNumeroAsync(CancellationToken cancellationToken = default)
    {
        int? ultimo = await Consultar()
            .Select(respaldo => (int?)respaldo.Numero)
            .MaxAsync(cancellationToken)
            .ConfigureAwait(false);

        return ultimo ?? 0;
    }
}

/// <summary>Repositorio de importaciones de Excel.</summary>
public sealed class ImportacionRepositorio : Repositorio<Importacion, int>, IImportacionRepositorio
{
    public ImportacionRepositorio(RerumDbContext contexto)
        : base(contexto)
    {
    }
}
