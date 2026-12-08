using System.Globalization;
using Rerum.Application.Abstractions;
using Rerum.Application.Compras;
using Rerum.Application.Movimientos;
using Rerum.Application.Operaciones;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Domain.Reglas;

namespace Rerum.Application.Aprobaciones;

/// <summary>
/// Resuelve aprobaciones dentro de una transacción. El bloqueo asesor por
/// solicitud hace que toda petición concurrente vuelva a leer el estado
/// después de la primera resolución.
/// </summary>
public sealed class AprobacionesService : IAprobacionesService
{
    private const int LongitudMaximaMotivo = 300;

    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IContextoUsuario _contextoUsuario;
    private readonly TimeProvider _reloj;

    public AprobacionesService(
        IUnidadDeTrabajo unidadDeTrabajo,
        IContextoUsuario contextoUsuario,
        TimeProvider reloj)
    {
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(contextoUsuario);
        ArgumentNullException.ThrowIfNull(reloj);

        _unidadDeTrabajo = unidadDeTrabajo;
        _contextoUsuario = contextoUsuario;
        _reloj = reloj;
    }

    public async Task<BandejaAprobacionesResultado> ListarPendientesAsync(
        CancellationToken cancellationToken = default)
    {
        ValidarAprobador();

        IReadOnlyList<Compra> compras = await _unidadDeTrabajo.Compras
            .ListarPendientesAsync(cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<Movimiento> movimientos = await _unidadDeTrabajo.Movimientos
            .ListarPendientesAsync(cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<Prestamo> prestamos = await _unidadDeTrabajo.Prestamos
            .ListarPendientesAsync(cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<Baja> bajas = await _unidadDeTrabajo.Bajas
            .ListarPendientesAsync(cancellationToken)
            .ConfigureAwait(false);

        List<AprobacionPendiente> comprasDto = [];
        foreach (Compra compra in compras)
        {
            comprasDto.Add(await MapearCompraAsync(compra, cancellationToken).ConfigureAwait(false));
        }

        List<AprobacionPendiente> movimientosDto = [];
        foreach (Movimiento movimiento in movimientos)
        {
            movimientosDto.Add(await MapearMovimientoAsync(movimiento, cancellationToken).ConfigureAwait(false));
        }

        List<AprobacionPendiente> prestamosDto = [];
        foreach (Prestamo prestamo in prestamos)
        {
            prestamosDto.Add(await MapearPrestamoAsync(prestamo, cancellationToken).ConfigureAwait(false));
        }

        List<AprobacionPendiente> bajasDto = [];
        foreach (Baja baja in bajas)
        {
            bajasDto.Add(await MapearBajaAsync(baja, cancellationToken).ConfigureAwait(false));
        }

        return new BandejaAprobacionesResultado
        {
            Compras = comprasDto,
            Movimientos = movimientosDto,
            Prestamos = prestamosDto,
            Bajas = bajasDto
        };
    }

    public Task AprobarMovimientoAsync(int id, IReadOnlyDictionary<string, IReadOnlyList<CantidadPorTalla>> distribuciones,
        CancellationToken ct = default) => ResolverInternoAsync(TipoSolicitudAprobacion.Movimiento, id, true, null, ct, distribuciones);

    public Task ResolverAsync(TipoSolicitudAprobacion tipo, int idSolicitud, bool aprobar, string? motivoRechazo = null,
        CancellationToken cancellationToken = default)
        => ResolverInternoAsync(tipo, idSolicitud, aprobar, motivoRechazo, cancellationToken);

    private async Task ResolverInternoAsync(
        TipoSolicitudAprobacion tipo,
        int idSolicitud,
        bool aprobar,
        string? motivoRechazo,
        CancellationToken cancellationToken,
        IReadOnlyDictionary<string, IReadOnlyList<CantidadPorTalla>>? distribuciones = null)
    {
        Usuario aprobador = ValidarAprobador();

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idSolicitud);

        string? motivo = aprobar ? null : NormalizarMotivo(motivoRechazo);
        string clave = ObtenerClave(tipo);
        DateTimeOffset ahora = _reloj.GetUtcNow();

        await _unidadDeTrabajo.IniciarTransaccionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (tipo == TipoSolicitudAprobacion.Compra)
            {
                await _unidadDeTrabajo.BloquearGestionUsuariosAsync(cancellationToken).ConfigureAwait(false);
                aprobador = await OperadorCompras.ValidarAsync(_unidadDeTrabajo, _contextoUsuario, cancellationToken).ConfigureAwait(false);
            }

            if (tipo == TipoSolicitudAprobacion.Movimiento)
            {
                await _unidadDeTrabajo.BloquearGestionUsuariosAsync(cancellationToken).ConfigureAwait(false);
                aprobador = await MovimientosService.ValidarEscrituraAsync(_unidadDeTrabajo, _contextoUsuario, cancellationToken)
                    .ConfigureAwait(false);
                ReglasAprobacion.ValidarAprobador(aprobador);
            }

            await _unidadDeTrabajo.BloquearOperacionAsync(clave, idSolicitud, cancellationToken)
                .ConfigureAwait(false);

            switch (tipo)
            {
                case TipoSolicitudAprobacion.Compra:
                    await ResolverCompraAsync(idSolicitud, aprobador.Id, aprobar, motivo, ahora, cancellationToken)
                        .ConfigureAwait(false);
                    break;
                case TipoSolicitudAprobacion.Movimiento:
                    await ResolverMovimientoAsync(idSolicitud, aprobador.Id, aprobar, motivo, ahora, distribuciones, cancellationToken)
                        .ConfigureAwait(false);
                    break;
                case TipoSolicitudAprobacion.Prestamo:
                    await ResolverPrestamoAsync(idSolicitud, aprobador.Id, aprobar, motivo, ahora, cancellationToken)
                        .ConfigureAwait(false);
                    break;
                case TipoSolicitudAprobacion.Baja:
                    await ResolverBajaAsync(idSolicitud, aprobador.Id, aprobar, motivo, ahora, cancellationToken)
                        .ConfigureAwait(false);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(tipo));
            }

            await _unidadDeTrabajo.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);
            await _unidadDeTrabajo.ConfirmarTransaccionAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await _unidadDeTrabajo.RevertirTransaccionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private async Task ResolverCompraAsync(
        int id,
        int idAprobador,
        bool aprobar,
        string? motivo,
        DateTimeOffset fecha,
        CancellationToken cancellationToken)
    {
        if (aprobar)
        {
            await EfectosInventario.BloquearActivosAsync(_unidadDeTrabajo, cancellationToken).ConfigureAwait(false);
        }

        Compra entidad = await _unidadDeTrabajo.Compras
            .ObtenerConDetallesAsync(id, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new SolicitudAprobacionNoEncontradaException();

        if (aprobar)
        {
            entidad.Aprobar(idAprobador, fecha);
            await ComprasService.AplicarCompraPendienteAsync(_unidadDeTrabajo, entidad, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            entidad.Rechazar(idAprobador, motivo!, fecha);
        }
    }

    private async Task ResolverMovimientoAsync(
        int id,
        int idAprobador,
        bool aprobar,
        string? motivo,
        DateTimeOffset fecha,
        IReadOnlyDictionary<string, IReadOnlyList<CantidadPorTalla>>? distribuciones, CancellationToken cancellationToken)
    {
        Movimiento entidad = await _unidadDeTrabajo.Movimientos
            .ObtenerConDetallesAsync(id, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new SolicitudAprobacionNoEncontradaException();

        if (aprobar)
        {
            await MovimientosService.AprobarPendienteAsync(_unidadDeTrabajo, entidad, idAprobador, fecha, cancellationToken, distribuciones)
                .ConfigureAwait(false);
        }
        else
        {
            entidad.Rechazar(idAprobador, motivo!, fecha);
        }
    }

    private async Task ResolverPrestamoAsync(
        int id,
        int idAprobador,
        bool aprobar,
        string? motivo,
        DateTimeOffset fecha,
        CancellationToken cancellationToken)
    {
        await EfectosInventario.BloquearActivosAsync(_unidadDeTrabajo, cancellationToken).ConfigureAwait(false);
        Prestamo entidad = await _unidadDeTrabajo.Prestamos
            .ObtenerConDetallesAsync(id, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new SolicitudAprobacionNoEncontradaException();

        if (aprobar)
        {
            entidad.Aprobar(idAprobador, fecha);
            await EfectosInventario.MarcarPrestamoAprobadoAsync(_unidadDeTrabajo, entidad, cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            entidad.Rechazar(idAprobador, motivo!, fecha);
            EstadoPrestamo finalizado = await EfectosInventario
                .ObtenerEstadoAsync(_unidadDeTrabajo, EstadoPrestamoCodigo.Finalizado, cancellationToken)
                .ConfigureAwait(false);
            entidad.IdEstado = finalizado.Id;
        }
    }

    private async Task ResolverBajaAsync(
        int id,
        int idAprobador,
        bool aprobar,
        string? motivo,
        DateTimeOffset fecha,
        CancellationToken cancellationToken)
    {
        Baja entidad = await _unidadDeTrabajo.Bajas
            .ObtenerPorIdAsync(id, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new SolicitudAprobacionNoEncontradaException();

        if (aprobar)
        {
            entidad.Aprobar(idAprobador, fecha);

            if (entidad.Tipo == TipoBaja.Logica && entidad.CodigoBarras is { } codigo)
            {
                await EfectosInventario.BloquearActivosAsync(_unidadDeTrabajo, cancellationToken).ConfigureAwait(false);
                Producto producto = await _unidadDeTrabajo.Productos.ObtenerPorIdAsync(codigo, cancellationToken)
                        .ConfigureAwait(false)
                    ?? throw new ReglaNegocioException($"El producto {codigo} ya no existe.");
                await EfectosInventario.AplicarBajaLogicaAsync(_unidadDeTrabajo, producto, idAprobador, fecha, cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        else
        {
            entidad.Rechazar(idAprobador, motivo!, fecha);
        }
    }

    private async Task<AprobacionPendiente> MapearCompraAsync(
        Compra compra,
        CancellationToken cancellationToken)
        => new AprobacionPendiente
        {
            Tipo = "COMPRA",
            Id = compra.Id,
            Solicitante = await ObtenerNombreAsync(compra.IdAdmin, cancellationToken).ConfigureAwait(false),
            FechaHoraSolicitud = compra.FechaHoraSolicitud,
            Resumen = $"{(await _unidadDeTrabajo.Proveedores.ObtenerPorIdAsync(compra.IdProveedor, cancellationToken).ConfigureAwait(false))?.Nombre ?? "Proveedor sin nombre"}"
                + $"; {compra.Detalles.Count} detalles; monto ${compra.Monto.ToString("0.00", CultureInfo.InvariantCulture)}"
        };

    private async Task<AprobacionPendiente> MapearMovimientoAsync(
        Movimiento movimiento,
        CancellationToken cancellationToken)
        => new AprobacionPendiente
        {
            Tipo = "MOVIMIENTO",
            Id = movimiento.Id,
            Solicitante = await ObtenerNombreAsync(movimiento.IdAdmin, cancellationToken).ConfigureAwait(false),
            FechaHoraSolicitud = movimiento.FechaHoraSolicitud,
            Resumen = $"{movimiento.Tipo.ACodigo()}; "
                + $"{(await _unidadDeTrabajo.Trabajadores.ObtenerPorIdAsync(movimiento.IdTrabajador, cancellationToken).ConfigureAwait(false))?.Nombres ?? "Trabajador sin nombre"}"
                + $"; cantidad {movimiento.Cantidad.ToString(CultureInfo.InvariantCulture)}"
        };

    private async Task<AprobacionPendiente> MapearPrestamoAsync(
        Prestamo prestamo,
        CancellationToken cancellationToken)
        => new AprobacionPendiente
        {
            Tipo = "PRESTAMO",
            Id = prestamo.Id,
            Solicitante = await ObtenerNombreAsync(prestamo.IdAdmin, cancellationToken).ConfigureAwait(false),
            FechaHoraSolicitud = prestamo.FechaHoraSolicitud,
            Resumen = $"{(await _unidadDeTrabajo.Trabajadores.ObtenerPorIdAsync(prestamo.IdTrabajador, cancellationToken).ConfigureAwait(false))?.Nombres ?? "Trabajador sin nombre"}"
                + $"; activos: {prestamo.Detalles.Count}"
        };

    private async Task<AprobacionPendiente> MapearBajaAsync(
        Baja baja,
        CancellationToken cancellationToken)
        => new AprobacionPendiente
        {
            Tipo = "BAJA",
            Id = baja.Id,
            Solicitante = await ObtenerNombreAsync(baja.IdAdmin, cancellationToken).ConfigureAwait(false),
            FechaHoraSolicitud = baja.FechaHoraSolicitud,
            Resumen = $"{baja.Tipo.ACodigo()}; {baja.CodigoBarrasSnapshot} — {baja.NombreProductoSnapshot}"
        };

    private async Task<string> ObtenerNombreAsync(int idUsuario, CancellationToken cancellationToken)
    {
        Usuario? usuario = await _unidadDeTrabajo.Usuarios
            .ObtenerPorIdAsync(idUsuario, cancellationToken)
            .ConfigureAwait(false);
        return usuario?.Nombres ?? "Usuario no disponible";
    }

    private Usuario ValidarAprobador()
    {
        Usuario usuario = _contextoUsuario.Usuario
            ?? throw new ReglaNegocioException("Se requiere una sesión autenticada.");

        ReglasAprobacion.ValidarAprobador(usuario);
        return usuario;
    }

    private static string NormalizarMotivo(string? motivo)
    {
        if (string.IsNullOrWhiteSpace(motivo))
        {
            throw new ArgumentException("Debe indicar el motivo del rechazo.", nameof(motivo));
        }

        string normalizado = motivo.Trim();
        if (normalizado.Length > LongitudMaximaMotivo)
        {
            throw new ArgumentException(
                $"El motivo no puede superar {LongitudMaximaMotivo} caracteres.",
                nameof(motivo));
        }

        return normalizado;
    }

    private static string ObtenerClave(TipoSolicitudAprobacion tipo) => tipo switch
    {
        TipoSolicitudAprobacion.Compra => "COMPRA",
        TipoSolicitudAprobacion.Movimiento => "MOVIMIENTO",
        TipoSolicitudAprobacion.Prestamo => "PRESTAMO",
        TipoSolicitudAprobacion.Baja => "BAJA",
        _ => throw new ArgumentOutOfRangeException(nameof(tipo))
    };
}
