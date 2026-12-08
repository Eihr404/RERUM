using System.Globalization;
using System.Text.Json;
using Rerum.Contracts.Comun;

namespace Rerum.Desktop.ViewModels;

internal sealed record FilaAuditoria(AuditoriaDto Registro, string FechaLocal, string Actor, string CuentaAfectada);

internal static class PresentacionAuditoria
{
    public static bool IntentarIntervalo(DateTime? desde, DateTime? hasta, TimeZoneInfo zona,
        out DateTime? inicioUtc, out DateTime? finUtc)
    {
        inicioUtc = null;
        finUtc = null;
        if (desde?.Date > hasta?.Date || hasta?.Date == DateTime.MaxValue.Date)
        {
            return false;
        }

        try
        {
            inicioUtc = desde is { } inicio ? Convertir(inicio.Date, zona) : null;
            finUtc = hasta is { } fin ? Convertir(fin.Date.AddDays(1), zona).AddTicks(-1) : null;
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    public static FilaAuditoria Fila(AuditoriaDto registro, TimeZoneInfo zona)
        => new(registro, TimeZoneInfo.ConvertTime(registro.FechaHora, zona)
            .ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture),
            registro.Actor is { } actor ? Identidad(actor, registro.UsuarioActor)
                : registro.Origen == "sistema" ? "Sistema" : "Sin actor autenticado",
            registro.CuentaAfectada is { } cuenta ? Identidad(cuenta, registro.UsuarioAfectado) : "—");

    public static string Detalle(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return "Sin datos registrados.";
        }

        try
        {
            using var documento = JsonDocument.Parse(json);
            if (documento.RootElement.ValueKind != JsonValueKind.Object)
            {
                return "Sin datos registrados.";
            }

            var campos = documento.RootElement.EnumerateObject().Select(campo =>
            {
                if (campo.NameEquals("camposOmitidos") || campo.Value.ToString() == "[OCULTO]")
                {
                    return "Información protegida";
                }

                return campo.Value.ValueKind switch
                {
                    JsonValueKind.True => $"{campo.Name}: Sí",
                    JsonValueKind.False => $"{campo.Name}: No",
                    JsonValueKind.Null => $"{campo.Name}: Sin valor",
                    JsonValueKind.Number or JsonValueKind.String => $"{campo.Name}: {campo.Value}",
                    _ => "Información protegida"
                };
            }).Distinct(StringComparer.Ordinal).ToArray();
            return campos.Length == 0 ? "Sin datos registrados." : string.Join(Environment.NewLine, campos);
        }
        catch (JsonException)
        {
            return "Detalle no disponible.";
        }
    }

    private static DateTime Convertir(DateTime fecha, TimeZoneInfo zona)
        => TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(fecha, DateTimeKind.Unspecified), zona);

    private static string Identidad(int id, string? usuario)
        => string.IsNullOrWhiteSpace(usuario) ? $"ID {id}" : $"{usuario} (ID {id})";
}
