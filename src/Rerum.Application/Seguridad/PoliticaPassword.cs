namespace Rerum.Application.Seguridad;

/// <summary>
/// Parámetros de contraseñas acordados en la documentación de seguridad.
/// </summary>
public static class PoliticaPassword
{
    /// <summary>Prefijo del formato almacenado en la base.</summary>
    public const string Prefijo = "PBKDF2-SHA256";

    /// <summary>Iteraciones de PBKDF2-HMAC-SHA256 usadas por el sistema.</summary>
    public const int IteracionesActuales = 600_000;

    /// <summary>Longitud mínima de una contraseña.</summary>
    public const int LongitudMinima = 12;

    /// <summary>Longitud de la sal en bytes (128 bits).</summary>
    public const int LongitudSal = 16;

    /// <summary>Longitud del hash en bytes (256 bits).</summary>
    public const int LongitudHash = 32;

    /// <summary>Límite defensivo para sales de formatos antiguos o ajenos.</summary>
    internal const int LongitudSalMaxima = 64;

    /// <summary>Límite defensivo para hashes de formatos antiguos o ajenos.</summary>
    internal const int LongitudHashMaxima = 128;
}
