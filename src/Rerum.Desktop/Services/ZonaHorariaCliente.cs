namespace Rerum.Desktop.Services;

internal static class ZonaHorariaCliente
{
    public static TimeZoneInfo Local { get; } = ResolverConfiguracion();
    public static TimeZoneInfo Ecuador { get; } = ResolverZonaGuayaquil();

    private static TimeZoneInfo ResolverConfiguracion()
    {
        string? id = Environment.GetEnvironmentVariable("RERUM_ZONA_HORARIA");
        return !string.IsNullOrWhiteSpace(id) && TimeZoneInfo.TryFindSystemTimeZoneById(id.Trim(), out var zona)
            ? zona : ResolverZonaGuayaquil();
    }

    private static TimeZoneInfo ResolverZonaGuayaquil()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("America/Guayaquil");
        }
        catch (TimeZoneNotFoundException)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("SA Pacific Standard Time");
            }
            catch (TimeZoneNotFoundException)
            {
                return TimeZoneInfo.CreateCustomTimeZone(
                    "America/Guayaquil",
                    TimeSpan.FromHours(-5),
                    "Hora de Ecuador",
                    "Hora de Ecuador");
            }
        }
    }
}
