using Microsoft.EntityFrameworkCore;
using Rerum.Application.Configuration;
using Rerum.Application.Indicadores;
using Rerum.Domain.Enums;
using Rerum.Infrastructure.Persistence;

namespace Rerum.Infrastructure.Indicadores;

/// <summary>Consultas agregadas de indicadores sobre operaciones persistidas.</summary>
public sealed class IndicadoresService(RerumDbContext contexto, ZonaHorariaRerum zona, TimeProvider reloj) : IIndicadoresService
{
    public async Task<IndicadoresResumen> ObtenerResumenAsync(
        DateOnly desde,
        DateOnly hasta,
        CancellationToken cancellationToken = default)
    {
        if (desde > hasta || hasta == DateOnly.MaxValue)
        {
            throw new ArgumentException("El período indicado no es válido.");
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
}
