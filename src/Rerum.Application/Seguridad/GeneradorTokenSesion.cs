using System.Security.Cryptography;
using System.Text;

namespace Rerum.Application.Seguridad;

/// <summary>
/// Implementación de tokens de sesión: 256 bits aleatorios codificados en
/// Base64Url y hash SHA-256 en Base64 para almacenar únicamente la huella.
/// </summary>
public sealed class GeneradorTokenSesion : IGeneradorTokenSesion
{
    /// <summary>Longitud en bytes del token generado (256 bits).</summary>
    public const int LongitudTokenBytes = 32;

    /// <inheritdoc />
    public string Generar()
        => ConvertirABase64Url(RandomNumberGenerator.GetBytes(LongitudTokenBytes));

    /// <inheritdoc />
    public string CalcularHash(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(hash);
    }

    private static string ConvertirABase64Url(byte[] bytes)
        => Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
