using Microsoft.EntityFrameworkCore;
using Rerum.Application.Configuration;
using Rerum.Application.Indicadores;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Infrastructure.Persistence;

namespace Rerum.Infrastructure.Indicadores;

/// <summary>Consultas agregadas de indicadores sobre operaciones persistidas.</summary>
public sealed class IndicadoresService(RerumDbContext contexto, ZonaHorariaRerum zona, TimeProvider reloj) : IIndicadoresService
{
    private const int VentanaCaducidadDias = 30;

    public async Task<IndicadoresResumen> ObtenerResumenAsync(
        DateOnly desde,
        DateOnly hasta,
        CancellationToken cancellationToken = default)
    {
        if (desde > hasta || hasta == DateOnly.MaxValue)
        {
            throw new ArgumentException("El per\u00EDodo indicado no es v\u00E1lido.");
        }

        DateTimeOffset inicio = zona.InicioDelDia(desde);
        DateTimeOffset finExclusivo = zona.InicioDelDia(hasta.AddDays(1));
        DateTimeOffset ahora = reloj.GetUtcNow();

        int productos = await contexto.Productos.AsNoTracking().CountAsync(
            producto => producto.Estado != EstadoProducto.Baja, cancellationToken).ConfigureAwait(false);
        int bajoMinimo = await contexto.Productos.AsNoTracking().CountAsync(
            producto => producto.Estado != EstadoProducto.Baja
                && producto.Tipo == TipoProducto.Consumible
                && producto.CantidadActual <= producto.StockMinimo, cancellationToken).ConfigureAwait(false);
        int usuarios = await contexto.Usuarios.AsNoTracking().CountAsync(usuario => usuario.Activo, cancellationToken)
            .ConfigureAwait(false);
        int trabajadores = await contexto.Trabajadores.AsNoTracking().CountAsync(trabajador => trabajador.Activo, cancellationToken)
            .ConfigureAwait(false);
        int prestamosPeriodo = await contexto.Prestamos.AsNoTracking().CountAsync(
            prestamo => prestamo.FechaHoraSalida >= inicio && prestamo.FechaHoraSalida < finExclusivo,
            cancellationToken).ConfigureAwait(false);
        int prestamosAprobados = await contexto.Prestamos.AsNoTracking().CountAsync(
            prestamo => prestamo.FechaHoraSalida >= inicio && prestamo.FechaHoraSalida < finExclusivo
                && prestamo.EstadoAprobacion == EstadoAprobacion.Aprobada,
            cancellationToken).ConfigureAwait(false);
        int devoluciones = await contexto.Prestamos.AsNoTracking().CountAsync(
            prestamo => prestamo.FechaHoraDevolucion >= inicio && prestamo.FechaHoraDevolucion < finExclusivo,
            cancellationToken).ConfigureAwait(false);
        int prestamosPendientes = await contexto.Prestamos.AsNoTracking().CountAsync(
            prestamo => prestamo.EstadoAprobacion == EstadoAprobacion.Pendiente, cancellationToken).ConfigureAwait(false);
        int atrasados = await contexto.Prestamos.AsNoTracking().CountAsync(
            prestamo => prestamo.EstadoAprobacion == EstadoAprobacion.Aprobada
                && prestamo.Estado != null && prestamo.Estado.Codigo != EstadoPrestamoCodigo.Finalizado
                && prestamo.FechaHoraDevolucion == null && prestamo.FechaHoraLimite < ahora,
            cancellationToken).ConfigureAwait(false);
        int bajasPeriodo = await contexto.Bajas.AsNoTracking().CountAsync(
            baja => baja.FechaBaja >= inicio && baja.FechaBaja < finExclusivo, cancellationToken).ConfigureAwait(false);
        int bajasFisicas = await contexto.Bajas.AsNoTracking().CountAsync(
            baja => baja.FechaBaja >= inicio && baja.FechaBaja < finExclusivo && baja.Tipo == TipoBaja.Fisica,
            cancellationToken).ConfigureAwait(false);
        int bajasLogicas = await contexto.Bajas.AsNoTracking().CountAsync(
            baja => baja.FechaBaja >= inicio && baja.FechaBaja < finExclusivo && baja.Tipo == TipoBaja.Logica,
            cancellationToken).ConfigureAwait(false);
        int bajasPendientes = await contexto.Bajas.AsNoTracking().CountAsync(
            baja => baja.EstadoAprobacion == EstadoAprobacion.Pendiente, cancellationToken).ConfigureAwait(false);

        return new IndicadoresResumen(
            desde, hasta, productos, bajoMinimo, usuarios, trabajadores,
            prestamosPeriodo, prestamosAprobados, devoluciones, prestamosPendientes, atrasados,
            bajasPeriodo, bajasFisicas, bajasLogicas, bajasPendientes);
    }

    public async Task<InicioIndicadores> ObtenerInicioAsync(DateOnly desde, DateOnly hasta, int idUsuario,
        bool administrador, int? limiteAlertas = 8, CancellationToken cancellationToken = default)
    {
        ValidarPeriodo(desde, hasta);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idUsuario);

        DateOnly hoy = DateOnly.FromDateTime(zona.ALocal(reloj.GetUtcNow()).DateTime);
        DateTimeOffset inicio = zona.InicioDelDia(desde);
        DateTimeOffset finExclusivo = zona.InicioDelDia(hasta.AddDays(1));
        DateTimeOffset ahora = reloj.GetUtcNow();
        DateOnly limiteCaducidad = hoy.AddDays(VentanaCaducidadDias);

        IQueryable<Producto> productos = contexto.Productos.AsNoTracking()
            .Where(item => item.Estado != EstadoProducto.Baja);
        IQueryable<Producto> activos = productos.Where(item => item.Tipo == TipoProducto.Activo);
        int totalActivos = await activos.CountAsync(cancellationToken).ConfigureAwait(false);
        int prestados = await activos.CountAsync(item => contexto.DetallesPrestamo.Any(detalle =>
            detalle.CodigoBarras == item.CodigoBarras && detalle.Prestamo != null
            && detalle.Prestamo.EstadoAprobacion == EstadoAprobacion.Aprobada
            && detalle.Prestamo.Estado != null
            && detalle.Prestamo.Estado.Codigo != EstadoPrestamoCodigo.Finalizado
            && detalle.Prestamo.FechaHoraDevolucion == null), cancellationToken).ConfigureAwait(false);
        int disponibles = await activos.CountAsync(item => !contexto.DetallesPrestamo.Any(detalle =>
                detalle.CodigoBarras == item.CodigoBarras && detalle.Prestamo != null
                && detalle.Prestamo.EstadoAprobacion == EstadoAprobacion.Aprobada
                && detalle.Prestamo.Estado != null
                && detalle.Prestamo.Estado.Codigo != EstadoPrestamoCodigo.Finalizado
                && detalle.Prestamo.FechaHoraDevolucion == null)
            && item.Estado == EstadoProducto.Disponible
            && item.EstadoOperativo != EstadoOperativoProducto.FueraDeServicio
            && item.CantidadActual >= 1, cancellationToken).ConfigureAwait(false);
        int noDisponibles = totalActivos - prestados - disponibles;

        IQueryable<Producto> consumibles = productos.Where(item => item.Tipo == TipoProducto.Consumible);
        int registrados = await consumibles.CountAsync(cancellationToken).ConfigureAwait(false);
        int bajoMinimo = await consumibles.CountAsync(item => item.CantidadActual <= item.StockMinimo,
            cancellationToken).ConfigureAwait(false);
        int agotados = await consumibles.CountAsync(item => item.CantidadActual == 0,
            cancellationToken).ConfigureAwait(false);

        IQueryable<Producto> consultaAlertas = consumibles.Where(item => item.CantidadActual <= item.StockMinimo)
            .OrderBy(item => item.CantidadActual).ThenBy(item => item.Nombre);
        if (limiteAlertas is > 0)
        {
            consultaAlertas = consultaAlertas.Take(limiteAlertas.Value);
        }

        var alertasCrudas = await consultaAlertas.Select(item => new
        {
            item.CodigoBarras,
            item.Nombre,
            item.CantidadActual,
            item.StockMinimo,
            item.Imagen,
            item.IdCategoria,
            Categoria = item.Categoria == null ? "" : item.Categoria.NombreArea
        })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        var unidades = await contexto.MedidasProducto.AsNoTracking()
            .Where(item => alertasCrudas.Select(alerta => alerta.CodigoBarras).Contains(item.CodigoBarras))
            .Select(item => new { item.CodigoBarras, Nombre = item.Medida == null ? "" : item.Medida.Nombre })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<AlertaStock> alertas = alertasCrudas.Select(item => new AlertaStock(
            item.CodigoBarras, item.Nombre, item.CantidadActual, item.StockMinimo,
            unidades.FirstOrDefault(unidad => unidad.CodigoBarras == item.CodigoBarras)?.Nombre ?? "Unidad no indicada",
            item.CantidadActual == 0 ? "Agotado" : "Bajo", item.Imagen, item.IdCategoria, item.Categoria)).ToArray();

        var fechasCaducidad = await contexto.FechasProducto.AsNoTracking().Where(item => item.Caducidad.HasValue
                && (item.Caducidad < hoy || (item.Caducidad >= hoy && item.Caducidad <= limiteCaducidad))
                && item.Producto != null && item.Producto.Estado != EstadoProducto.Baja)
            .Select(item => new { item.CodigoBarras, Nombre = item.Producto!.Nombre, Caducidad = item.Caducidad!.Value })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<AlertaCaducidad> alertasCaducidad = fechasCaducidad.GroupBy(item => item.CodigoBarras)
            .SelectMany(grupo =>
            {
                var vencida = grupo.Where(item => item.Caducidad < hoy).OrderBy(item => item.Caducidad).FirstOrDefault();
                var proxima = grupo.Where(item => item.Caducidad >= hoy && item.Caducidad <= limiteCaducidad)
                    .OrderBy(item => item.Caducidad).FirstOrDefault();
                return new[]
                {
                    vencida is null ? null : new AlertaCaducidad(vencida.CodigoBarras, vencida.Nombre, vencida.Caducidad, "Caducado"),
                    proxima is null ? null : new AlertaCaducidad(proxima.CodigoBarras, proxima.Nombre, proxima.Caducidad, "Por caducar")
                }.OfType<AlertaCaducidad>();
            })
            .OrderBy(item => item.Caducidad).ThenBy(item => item.Codigo).ToArray();
        int caducados = alertasCaducidad.Count(item => item.Estado == "Caducado");
        int porCaducar = alertasCaducidad.Count(item => item.Estado == "Por caducar");

        int atrasados = await contexto.Prestamos.AsNoTracking().CountAsync(item =>
            item.EstadoAprobacion == EstadoAprobacion.Aprobada && item.Estado != null
            && item.Estado.Codigo != EstadoPrestamoCodigo.Finalizado && item.FechaHoraDevolucion == null
            && item.FechaHoraLimite < ahora && (administrador || item.IdAdmin == idUsuario), cancellationToken)
            .ConfigureAwait(false);
        int solicitudesPendientes = administrador
            ? await contexto.Compras.CountAsync(item => item.Estado == EstadoCompra.Pendiente, cancellationToken).ConfigureAwait(false)
                + await contexto.Movimientos.CountAsync(item => item.EstadoAprobacion == EstadoAprobacion.Pendiente, cancellationToken).ConfigureAwait(false)
                + await contexto.Prestamos.CountAsync(item => item.EstadoAprobacion == EstadoAprobacion.Pendiente, cancellationToken).ConfigureAwait(false)
                + await contexto.Bajas.CountAsync(item => item.EstadoAprobacion == EstadoAprobacion.Pendiente, cancellationToken).ConfigureAwait(false)
            : await contexto.Movimientos.CountAsync(item => item.EstadoAprobacion == EstadoAprobacion.Pendiente
                && item.IdAdmin == idUsuario, cancellationToken).ConfigureAwait(false)
                + await contexto.Prestamos.CountAsync(item => item.EstadoAprobacion == EstadoAprobacion.Pendiente
                    && item.IdAdmin == idUsuario, cancellationToken).ConfigureAwait(false);

        var diferenciasCrudas = administrador
            ? await contexto.Productos.AsNoTracking()
                .Where(item => item.Estado != EstadoProducto.Baja && item.Tipo == TipoProducto.Consumible
                    && contexto.TallasProducto.Any(talla => talla.CodigoBarras == item.CodigoBarras)
                    && !contexto.MedidasProducto.Any(medida => medida.CodigoBarras == item.CodigoBarras))
                .Select(producto => new
                {
                    Codigo = producto.CodigoBarras,
                    producto.Nombre,
                    StockGeneral = producto.CantidadActual,
                    SumaTallas = contexto.TallasProducto.Where(talla => talla.CodigoBarras == producto.CodigoBarras)
                        .Sum(talla => (int?)talla.CantidadTalla) ?? 0
                })
                .Where(item => item.StockGeneral != item.SumaTallas)
                .OrderBy(item => item.Codigo).ToListAsync(cancellationToken).ConfigureAwait(false)
            : [];
        DiferenciaInventario[] diferenciasInventario = diferenciasCrudas.Select(item =>
            new DiferenciaInventario(item.Codigo, item.Nombre, item.StockGeneral, item.SumaTallas,
                item.StockGeneral - item.SumaTallas)).ToArray();
        int discrepancias = diferenciasInventario.Length;

        var prestamosPeriodo = contexto.Prestamos.AsNoTracking().Where(item =>
            item.EstadoAprobacion == EstadoAprobacion.Aprobada && item.FechaHoraAutorizacion != null
            && item.FechaHoraAutorizacion >= inicio && item.FechaHoraAutorizacion < finExclusivo
            && (administrador || item.IdAdmin == idUsuario));
        var devolucionesPeriodo = contexto.Prestamos.AsNoTracking().Where(item =>
            item.EstadoAprobacion == EstadoAprobacion.Aprobada && item.FechaHoraDevolucion >= inicio
            && item.FechaHoraDevolucion < finExclusivo && (administrador || item.IdAdmin == idUsuario));
        double desplazamientoHoras = zona.InicioDelDia(desde).Offset.TotalHours;
        var seriesPrestamos = await prestamosPeriodo.GroupBy(item => item.FechaHoraAutorizacion!.Value.AddHours(desplazamientoHoras).Date)
            .Select(grupo => new { Fecha = grupo.Key, Total = grupo.Count() }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var seriesDevoluciones = await devolucionesPeriodo.GroupBy(item => item.FechaHoraDevolucion!.Value.AddHours(desplazamientoHoras).Date)
            .Select(grupo => new { Fecha = grupo.Key, Total = grupo.Count() }).ToListAsync(cancellationToken).ConfigureAwait(false);
        var serie = Enumerable.Range(0, hasta.DayNumber - desde.DayNumber + 1).Select(offset =>
        {
            DateOnly fecha = desde.AddDays(offset);
            return new PuntoActividad(fecha,
                seriesPrestamos.FirstOrDefault(item => DateOnly.FromDateTime(item.Fecha) == fecha)?.Total ?? 0,
                seriesDevoluciones.FirstOrDefault(item => DateOnly.FromDateTime(item.Fecha) == fecha)?.Total ?? 0);
        }).ToArray();

        var recientes = new List<ActividadReciente>();
        var prestamosRecientes = await contexto.Prestamos.AsNoTracking().Where(item =>
            item.EstadoAprobacion == EstadoAprobacion.Aprobada && item.FechaHoraAutorizacion != null
            && (administrador || item.IdAdmin == idUsuario))
            .OrderByDescending(item => item.FechaHoraAutorizacion).Take(8)
            .Select(item => new
            {
                item.FechaHoraAutorizacion,
                item.IdAdmin,
                Responsable = item.Admin == null ? "" : item.Admin.Nombres,
                Trabajador = item.Trabajador == null ? "" : item.Trabajador.Nombres,
                Productos = item.Detalles.Select(d => d.Producto == null ? d.CodigoBarras : d.Producto.Nombre).ToArray()
            })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        recientes.AddRange(prestamosRecientes.Select(item => new ActividadReciente("Pr\u00E9stamo",
            string.Join(", ", item.Productos), zona.ALocal(item.FechaHoraAutorizacion!.Value),
            string.IsNullOrWhiteSpace(item.Trabajador) ? item.Responsable : item.Trabajador)));

        var devolucionesRecientes = await contexto.Prestamos.AsNoTracking().Where(item =>
            item.EstadoAprobacion == EstadoAprobacion.Aprobada && item.FechaHoraDevolucion != null
            && (administrador || item.IdAdmin == idUsuario))
            .OrderByDescending(item => item.FechaHoraDevolucion).Take(8)
            .Select(item => new
            {
                item.FechaHoraDevolucion,
                Trabajador = item.Trabajador == null ? "" : item.Trabajador.Nombres,
                Productos = item.Detalles.Select(d => d.Producto == null ? d.CodigoBarras : d.Producto.Nombre).ToArray()
            })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        recientes.AddRange(devolucionesRecientes.Select(item => new ActividadReciente("Devoluci\u00F3n",
            string.Join(", ", item.Productos), zona.ALocal(item.FechaHoraDevolucion!.Value), item.Trabajador)));

        var movimientosRecientes = await contexto.Movimientos.AsNoTracking().Where(item =>
            item.EstadoAprobacion == EstadoAprobacion.Aprobada && item.Tipo == TipoMovimiento.Salida
            && (administrador || item.IdAdmin == idUsuario))
            .OrderByDescending(item => item.FechaHoraAutorizacion ?? item.FechaHora).Take(8)
            .Select(item => new
            {
                Fecha = item.FechaHoraAutorizacion ?? item.FechaHora,
                item.IdAdmin,
                Responsable = item.Admin == null ? "" : item.Admin.Nombres,
                Trabajador = item.Trabajador == null ? "" : item.Trabajador.Nombres,
                Productos = item.Detalles.Select(d => d.Producto == null ? d.CodigoBarras : d.Producto.Nombre).ToArray()
            })
            .ToListAsync(cancellationToken).ConfigureAwait(false);
        recientes.AddRange(movimientosRecientes.Select(item => new ActividadReciente("Salida de consumibles",
            string.Join(", ", item.Productos), zona.ALocal(item.Fecha), string.IsNullOrWhiteSpace(item.Trabajador) ? item.Responsable : item.Trabajador)));

        if (administrador)
        {
            var comprasRecientes = await contexto.Compras.AsNoTracking().Where(item => item.Estado == EstadoCompra.Aprobada
                && item.FechaHoraAutorizacion != null).OrderByDescending(item => item.FechaHoraAutorizacion).Take(8)
                .Select(item => new
                {
                    item.FechaHoraAutorizacion,
                    Proveedor = item.Proveedor == null ? "Proveedor" : item.Proveedor.Nombre,
                    Responsable = item.Admin == null ? "" : item.Admin.Nombres,
                    item.Monto
                })
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            recientes.AddRange(comprasRecientes.Select(item => new ActividadReciente("Compra aprobada",
                $"{item.Proveedor} \u00B7 {item.Monto.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}",
                zona.ALocal(item.FechaHoraAutorizacion!.Value), item.Responsable)));

            var bajasRecientes = await contexto.Bajas.AsNoTracking().Where(item =>
                item.EstadoAprobacion == EstadoAprobacion.Aprobada && item.FechaHoraAutorizacion != null)
                .OrderByDescending(item => item.FechaHoraAutorizacion).Take(8)
                .Select(item => new
                {
                    item.FechaHoraAutorizacion,
                    item.NombreProductoSnapshot,
                    Responsable = item.Admin == null ? "" : item.Admin.Nombres
                })
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            recientes.AddRange(bajasRecientes.Select(item => new ActividadReciente("Baja autorizada",
                item.NombreProductoSnapshot, zona.ALocal(item.FechaHoraAutorizacion!.Value), item.Responsable)));
        }

        IReadOnlyList<ActividadReciente> actividadReciente = recientes.OrderByDescending(item => item.Fecha)
            .Take(5).ToArray();
        return new InicioIndicadores(desde, hasta, disponibles, prestados, noDisponibles, totalActivos,
            registrados, bajoMinimo, agotados, atrasados, caducados, porCaducar, solicitudesPendientes,
            discrepancias, serie, alertas, actividadReciente, alertasCaducidad, diferenciasInventario);
    }

    public async Task<ReportesIndicadores> ObtenerReportesAsync(DateOnly desde, DateOnly hasta,
        CancellationToken cancellationToken = default)
    {
        ValidarPeriodo(desde, hasta);
        DateTimeOffset inicio = zona.InicioDelDia(desde);
        DateTimeOffset finExclusivo = zona.InicioDelDia(hasta.AddDays(1));
        IQueryable<Producto> activos = contexto.Productos.AsNoTracking().Where(item => item.Estado != EstadoProducto.Baja);
        int disponibles = await activos.CountAsync(item => item.Tipo == TipoProducto.Activo
            && item.Estado == EstadoProducto.Disponible && item.EstadoOperativo != EstadoOperativoProducto.FueraDeServicio
            && item.CantidadActual >= 1 && !contexto.DetallesPrestamo.Any(detalle => detalle.CodigoBarras == item.CodigoBarras
                && detalle.Prestamo != null && detalle.Prestamo.EstadoAprobacion == EstadoAprobacion.Aprobada
                && detalle.Prestamo.Estado != null
                && detalle.Prestamo.Estado.Codigo != EstadoPrestamoCodigo.Finalizado
                && detalle.Prestamo.FechaHoraDevolucion == null), cancellationToken).ConfigureAwait(false);
        int prestados = await activos.CountAsync(item => item.Tipo == TipoProducto.Activo
            && contexto.DetallesPrestamo.Any(detalle => detalle.CodigoBarras == item.CodigoBarras
                && detalle.Prestamo != null && detalle.Prestamo.EstadoAprobacion == EstadoAprobacion.Aprobada
                && detalle.Prestamo.Estado != null
                && detalle.Prestamo.Estado.Codigo != EstadoPrestamoCodigo.Finalizado
                && detalle.Prestamo.FechaHoraDevolucion == null), cancellationToken).ConfigureAwait(false);
        int noDisponibles = await activos.CountAsync(item => item.Tipo == TipoProducto.Activo, cancellationToken).ConfigureAwait(false)
            - disponibles - prestados;
        int consumibles = await activos.CountAsync(item => item.Tipo == TipoProducto.Consumible, cancellationToken).ConfigureAwait(false);
        int bajoMinimo = await activos.CountAsync(item => item.Tipo == TipoProducto.Consumible
            && item.CantidadActual <= item.StockMinimo, cancellationToken).ConfigureAwait(false);
        int agotados = await activos.CountAsync(item => item.Tipo == TipoProducto.Consumible
            && item.CantidadActual == 0, cancellationToken).ConfigureAwait(false);
        var inventario = new ValorIndicador[]
        {
            new("Activos disponibles", disponibles), new("Activos prestados", prestados),
            new("Activos no disponibles", noDisponibles), new("Consumibles registrados", consumibles),
            new("Productos con stock bajo", bajoMinimo), new("Consumibles agotados", agotados),
            new("Pr\u00E9stamos activos", await contexto.Prestamos.CountAsync(item =>
                item.EstadoAprobacion == EstadoAprobacion.Aprobada && item.Estado != null
                    && item.Estado.Codigo != EstadoPrestamoCodigo.Finalizado && item.FechaHoraDevolucion == null,
                cancellationToken).ConfigureAwait(false)),
            new("Pr\u00E9stamos vencidos", await contexto.Prestamos.CountAsync(item =>
                item.EstadoAprobacion == EstadoAprobacion.Aprobada && item.Estado != null
                    && item.Estado.Codigo != EstadoPrestamoCodigo.Finalizado && item.FechaHoraDevolucion == null
                    && item.FechaHoraLimite < reloj.GetUtcNow(), cancellationToken).ConfigureAwait(false))
        };
        var categoriasDatos = await activos.GroupBy(item => item.IdCategoria)
            .Select(grupo => new { IdCategoria = grupo.Key, Conteo = grupo.Count() })
            .Join(contexto.CategoriasArea.AsNoTracking(), agregado => agregado.IdCategoria,
                categoria => categoria.Id, (agregado, categoria) => new { categoria.NombreArea, agregado.Conteo })
            .OrderBy(item => item.NombreArea).ToListAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ValorIndicador> categorias = categoriasDatos
            .Select(item => new ValorIndicador(item.NombreArea, item.Conteo)).ToArray();

        var salidas = contexto.DetallesMovimiento.AsNoTracking().Where(detalle => detalle.Movimiento != null
            && detalle.Movimiento.Tipo == TipoMovimiento.Salida
            && detalle.Movimiento.EstadoAprobacion == EstadoAprobacion.Aprobada
            && (detalle.Movimiento.FechaHoraAutorizacion ?? detalle.Movimiento.FechaHora) >= inicio
            && (detalle.Movimiento.FechaHoraAutorizacion ?? detalle.Movimiento.FechaHora) < finExclusivo);
        var consumoProductoDatos = await salidas.GroupBy(detalle => new
        {
            detalle.CodigoBarras,
            Nombre = detalle.Producto == null ? detalle.CodigoBarras : detalle.Producto.Nombre
        })
            .Select(grupo => new
            {
                grupo.Key.CodigoBarras,
                grupo.Key.Nombre,
                Valor = grupo.Sum(item => item.Cantidad)
            })
            .OrderByDescending(item => item.Valor).Take(100).ToListAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ValorIndicador> consumoProducto = consumoProductoDatos
            .Select(item => new ValorIndicador(item.Nombre + " \u00B7 " + item.CodigoBarras, item.Valor, "Unidad del producto"))
            .ToArray();

        var consumoTrabajadorDatos = await salidas.GroupBy(detalle => new
        {
            Trabajador = detalle.Movimiento!.Trabajador == null
                    ? "Trabajador no disponible" : detalle.Movimiento.Trabajador.Nombres,
            detalle.CodigoBarras,
            Producto = detalle.Producto == null ? detalle.CodigoBarras : detalle.Producto.Nombre
        })
            .Select(grupo => new
            {
                grupo.Key.Trabajador,
                grupo.Key.CodigoBarras,
                grupo.Key.Producto,
                Valor = grupo.Sum(item => item.Cantidad)
            })
            .OrderByDescending(item => item.Valor).Take(100).ToListAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ValorIndicador> consumoTrabajador = consumoTrabajadorDatos
            .Select(item => new ValorIndicador(item.Trabajador + " \u00B7 " + item.Producto + " ("
                + item.CodigoBarras + ")", item.Valor, "Unidad del producto")).ToArray();

        var consumoAreaDatos = await salidas.GroupBy(detalle => new
        {
            Area = detalle.Movimiento!.Trabajador == null || detalle.Movimiento.Trabajador.AreaTrabajo == null
                    ? "Sin \u00E1rea actual" : detalle.Movimiento.Trabajador.AreaTrabajo.Nombre,
            detalle.CodigoBarras,
            Producto = detalle.Producto == null ? detalle.CodigoBarras : detalle.Producto.Nombre
        })
            .Select(grupo => new
            {
                grupo.Key.Area,
                grupo.Key.CodigoBarras,
                grupo.Key.Producto,
                Valor = grupo.Sum(item => item.Cantidad)
            })
            .OrderByDescending(item => item.Valor).Take(100).ToListAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ValorIndicador> consumoArea = consumoAreaDatos
            .Select(item => new ValorIndicador(item.Area + " (\u00E1rea actual) \u00B7 " + item.Producto
                + " (" + item.CodigoBarras + ")", item.Valor, "Unidad del producto")).ToArray();

        var comprasProveedorDatos = await contexto.Compras.AsNoTracking().Where(item =>
                item.Estado == EstadoCompra.Aprobada
                && item.FechaHoraAutorizacion >= inicio && item.FechaHoraAutorizacion < finExclusivo)
            .GroupBy(item => item.Proveedor == null ? "Proveedor no disponible" : item.Proveedor.Nombre)
            .Select(grupo => new
            {
                Etiqueta = grupo.Key,
                Valor = grupo.Sum(item => item.Monto),
                Conteo = grupo.Count()
            })
            .OrderByDescending(item => item.Valor).ToListAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ValorIndicador> comprasProveedor = comprasProveedorDatos
            .Select(item => new ValorIndicador(item.Etiqueta, item.Valor, "USD", item.Conteo)).ToArray();

        double desplazamientoHoras = zona.InicioDelDia(desde).Offset.TotalHours;
        var comprasPeriodoDatos = await contexto.Compras.AsNoTracking().Where(item =>
                item.Estado == EstadoCompra.Aprobada
                && item.FechaHoraAutorizacion >= inicio && item.FechaHoraAutorizacion < finExclusivo)
            .GroupBy(item => item.FechaHoraAutorizacion!.Value.AddHours(desplazamientoHoras).Date)
            .Select(grupo => new
            {
                Fecha = grupo.Key,
                Valor = grupo.Sum(item => item.Monto),
                Conteo = grupo.Count()
            })
            .OrderBy(item => item.Fecha).ToListAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ValorIndicador> comprasPeriodo = comprasPeriodoDatos
            .Select(item => new ValorIndicador(item.Fecha.ToString("yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture), item.Valor, "USD", item.Conteo)).ToArray();

        var prestamosPeriodoDatos = await contexto.Prestamos.AsNoTracking().Where(item =>
                item.EstadoAprobacion == EstadoAprobacion.Aprobada
                && item.FechaHoraAutorizacion >= inicio && item.FechaHoraAutorizacion < finExclusivo)
            .GroupBy(item => item.FechaHoraAutorizacion!.Value.AddHours(desplazamientoHoras).Date)
            .Select(grupo => new { Fecha = grupo.Key, Conteo = grupo.Count() })
            .OrderBy(item => item.Fecha).ToListAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ValorIndicador> prestamosPeriodo = prestamosPeriodoDatos
            .Select(item => new ValorIndicador(item.Fecha.ToString("yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture), item.Conteo)).ToArray();

        var devolucionesPeriodoDatos = await contexto.Prestamos.AsNoTracking().Where(item =>
                item.EstadoAprobacion == EstadoAprobacion.Aprobada
                && item.FechaHoraDevolucion >= inicio && item.FechaHoraDevolucion < finExclusivo)
            .GroupBy(item => item.FechaHoraDevolucion!.Value.AddHours(desplazamientoHoras).Date)
            .Select(grupo => new { Fecha = grupo.Key, Conteo = grupo.Count() })
            .OrderBy(item => item.Fecha).ToListAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ValorIndicador> devolucionesPeriodo = devolucionesPeriodoDatos
            .Select(item => new ValorIndicador("Devoluciones " + item.Fecha.ToString("yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture), item.Conteo)).ToArray();

        var bajasDatos = await contexto.Bajas.AsNoTracking().Where(item =>
                item.EstadoAprobacion == EstadoAprobacion.Aprobada
                && item.FechaHoraAutorizacion >= inicio && item.FechaHoraAutorizacion < finExclusivo)
            .GroupBy(item => item.Tipo)
            .Select(grupo => new { Tipo = grupo.Key, Conteo = grupo.Count() })
            .OrderBy(item => item.Tipo).ToListAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ValorIndicador> bajas = bajasDatos
            .Select(item => new ValorIndicador(item.Tipo.ToString(), item.Conteo)).ToArray();

        return new ReportesIndicadores(desde, hasta, inventario, categorias, consumoProducto,
            consumoTrabajador, consumoArea, comprasProveedor, comprasPeriodo, prestamosPeriodo,
            devolucionesPeriodo, bajas);
    }
    private static void ValidarPeriodo(DateOnly desde, DateOnly hasta)
    {
        if (desde > hasta || hasta == DateOnly.MaxValue || hasta.DayNumber - desde.DayNumber > 3660)
        {
            throw new ArgumentException("El per\u00EDodo indicado no es v\u00E1lido.");
        }
    }
}
