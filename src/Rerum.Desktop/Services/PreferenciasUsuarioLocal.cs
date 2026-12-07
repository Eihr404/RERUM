using System.IO;
using System.Text.Json;

namespace Rerum.Desktop.Services;

/// <summary>
/// Datos no sensibles recordados localmente en el equipo del usuario.
/// Nunca almacena contraseñas ni tokens de sesión.
/// </summary>
public sealed record PreferenciasLocalesDto
{
    public string? UltimoUsuario { get; init; }

    public string? UrlServidor { get; init; }
}

/// <summary>Lee y guarda preferencias locales no sensibles del cliente WPF.</summary>
public interface IPreferenciasUsuarioLocal
{
    PreferenciasLocalesDto Cargar();

    void Guardar(PreferenciasLocalesDto preferencias);
}

/// <summary>Persistencia local en JSON bajo AppData local, sin secretos.</summary>
public sealed class PreferenciasUsuarioLocal : IPreferenciasUsuarioLocal
{
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly string _rutaArchivo;

    public PreferenciasUsuarioLocal(string? rutaArchivo = null)
    {
        _rutaArchivo = string.IsNullOrWhiteSpace(rutaArchivo)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Rerum",
                "preferencias_cliente.json")
            : rutaArchivo;
    }

    public PreferenciasLocalesDto Cargar()
    {
        try
        {
            if (!File.Exists(_rutaArchivo))
            {
                return new PreferenciasLocalesDto();
            }

            string contenido = File.ReadAllText(_rutaArchivo);
            return JsonSerializer.Deserialize<PreferenciasLocalesDto>(contenido, OpcionesJson)
                ?? new PreferenciasLocalesDto();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new PreferenciasLocalesDto();
        }
    }

    public void Guardar(PreferenciasLocalesDto preferencias)
    {
        ArgumentNullException.ThrowIfNull(preferencias);

        try
        {
            string? carpeta = Path.GetDirectoryName(_rutaArchivo);
            if (!string.IsNullOrWhiteSpace(carpeta))
            {
                Directory.CreateDirectory(carpeta);
            }

            string json = JsonSerializer.Serialize(preferencias, OpcionesJson);
            File.WriteAllText(_rutaArchivo, json);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // No bloquear el inicio de sesión si la carpeta local no es escribible.
        }
    }
}
