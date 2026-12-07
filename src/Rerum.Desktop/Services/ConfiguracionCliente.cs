using System.IO;
using System.Text.Json;

namespace Rerum.Desktop.Services;

/// <summary>Resuelve la URL base de la API sin requerir cambios de código fuente.</summary>
public static class ConfiguracionCliente
{
    public const string UrlPorDefecto = "http://localhost:5246";
    public const string VariableEntornoUrl = "RERUM_API_URL";

    public static string ObtenerUrlInicial(
        IPreferenciasUsuarioLocal? preferencias = null,
        string? directorioBase = null)
    {
        string? desdeEntorno = Environment.GetEnvironmentVariable(VariableEntornoUrl);
        if (TryNormalizarUrl(desdeEntorno, out Uri? uriEntorno))
        {
            return uriEntorno!.ToString().TrimEnd('/');
        }

        PreferenciasLocalesDto? guardadas = preferencias?.Cargar();
        if (TryNormalizarUrl(guardadas?.UrlServidor, out Uri? uriPreferencias))
        {
            return uriPreferencias!.ToString().TrimEnd('/');
        }

        string? desdeArchivo = LeerDesdeAppSettings(directorioBase ?? AppContext.BaseDirectory);
        if (TryNormalizarUrl(desdeArchivo, out Uri? uriArchivo))
        {
            return uriArchivo!.ToString().TrimEnd('/');
        }

        return UrlPorDefecto;
    }

    public static bool TryNormalizarUrl(string? valor, out Uri? uri)
    {
        uri = null;

        if (string.IsNullOrWhiteSpace(valor))
        {
            return false;
        }

        string limpia = valor.Trim().TrimEnd('/') + "/";
        if (!Uri.TryCreate(limpia, UriKind.Absolute, out Uri? candidata))
        {
            return false;
        }

        if (!string.Equals(candidata.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(candidata.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        uri = candidata;
        return true;
    }

    private static string? LeerDesdeAppSettings(string directorioBase)
    {
        string ruta = Path.Combine(directorioBase, "appsettings.json");
        if (!File.Exists(ruta))
        {
            return null;
        }

        try
        {
            using FileStream flujo = File.OpenRead(ruta);
            using JsonDocument documento = JsonDocument.Parse(flujo);

            if (documento.RootElement.TryGetProperty("Api", out JsonElement seccionApi)
                && seccionApi.TryGetProperty("BaseUrl", out JsonElement baseUrl)
                && baseUrl.ValueKind == JsonValueKind.String)
            {
                return baseUrl.GetString();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }

        return null;
    }
}
