namespace Rerum.Application.Configuration;

public sealed class ZonaHorariaRerum
{
    public const string ClaveConfiguracion = "ZonaHoraria";
    public const string ZonaPorDefecto = "America/Guayaquil";

    public ZonaHorariaRerum(TimeZoneInfo zona)
    {
        ArgumentNullException.ThrowIfNull(zona);
        Zona = zona;
    }

    public TimeZoneInfo Zona { get; }

    public DateTimeOffset ALocal(DateTimeOffset fecha) => TimeZoneInfo.ConvertTime(fecha, Zona);

    public DateTimeOffset InicioDelDia(DateOnly fecha)
    {
        DateTime inicio = fecha.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(inicio, Zona.GetUtcOffset(inicio)).ToUniversalTime();
    }

    public static ZonaHorariaRerum Desde(string? identificador)
    {
        string id = string.IsNullOrWhiteSpace(identificador) ? ZonaPorDefecto : identificador.Trim();
        try
        {
            return new ZonaHorariaRerum(TimeZoneInfo.FindSystemTimeZoneById(id));
        }
        catch (TimeZoneNotFoundException)
        {
            return new ZonaHorariaRerum(TimeZoneInfo.CreateCustomTimeZone(id, TimeSpan.FromHours(-5), id, id));
        }
        catch (InvalidTimeZoneException)
        {
            return new ZonaHorariaRerum(TimeZoneInfo.CreateCustomTimeZone(id, TimeSpan.FromHours(-5), id, id));
        }
    }
}
