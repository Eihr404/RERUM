using Rerum.Domain.Comun;

namespace Rerum.Domain.Reglas;

/// <summary>
/// Cálculo de la hora límite de un préstamo. Por defecto es 17:30 del día de
/// salida; si se registra una fecha y hora distintas, se respeta ese valor.
/// </summary>
public static class HoraLimitePrestamo
{
    /// <summary>Hora límite confirmada por la administración.</summary>
    public static readonly TimeOnly HoraPorDefecto = new(17, 30);

    public static DateTimeOffset Calcular(
        DateTimeOffset fechaHoraSalida,
        DateTimeOffset? fechaHoraIndicada = null,
        TimeOnly? horaPorDefecto = null)
    {
        if (fechaHoraIndicada is { } indicada)
        {
            if (indicada <= fechaHoraSalida)
            {
                throw new ReglaNegocioException("La fecha y hora límite debe ser posterior a la salida.");
            }

            return indicada;
        }

        TimeOnly hora = horaPorDefecto ?? HoraPorDefecto;
        DateTime fechaLimite = fechaHoraSalida.Date + hora.ToTimeSpan();
        DateTimeOffset limite = new(fechaLimite, fechaHoraSalida.Offset);

        if (limite <= fechaHoraSalida)
        {
            throw new ReglaNegocioException(
                "La hora límite por defecto ya pasó. Registre una fecha y hora de devolución distintas.");
        }

        return limite;
    }
}
