using System.Globalization;
using System.Security.Cryptography;
using Rerum.Domain.Comun;

namespace Rerum.Application.Seguridad;

/// <summary>
/// Implementación de PBKDF2-HMAC-SHA256 compatible con el formato que genera
/// scripts/Generar-HashPassword.ps1:
/// <c>PBKDF2-SHA256:&lt;iteraciones&gt;:&lt;sal-base64&gt;:&lt;hash-base64&gt;</c>.
/// </summary>
public sealed class ServicioPassword : IServicioPassword
{
    private const int LongitudSalBase64 = ((PoliticaPassword.LongitudSal + 2) / 3) * 4;
    private const int LongitudHashBase64 = ((PoliticaPassword.LongitudHash + 2) / 3) * 4;
    private static readonly string Iteraciones = PoliticaPassword.IteracionesActuales.ToString(CultureInfo.InvariantCulture);
    private static readonly int LongitudFormato = PoliticaPassword.Prefijo.Length
        + Iteraciones.Length + LongitudSalBase64 + LongitudHashBase64 + 3;
    private static readonly HashAlgorithmName Algoritmo = HashAlgorithmName.SHA256;

    /// <inheritdoc />
    public string Generar(string password)
    {
        ValidarPolitica(password);

        byte[] sal = RandomNumberGenerator.GetBytes(PoliticaPassword.LongitudSal);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            sal,
            PoliticaPassword.IteracionesActuales,
            Algoritmo,
            PoliticaPassword.LongitudHash);

        string salBase64 = Convert.ToBase64String(sal);
        string hashBase64 = Convert.ToBase64String(hash);

        return $"{PoliticaPassword.Prefijo}:{Iteraciones}:{salBase64}:{hashBase64}";
    }

    /// <inheritdoc />
    public ResultadoVerificacionPassword Verificar(string? password, string? hashAlmacenado)
    {
        Span<byte> sal = stackalloc byte[PoliticaPassword.LongitudSal];
        Span<byte> esperado = stackalloc byte[PoliticaPassword.LongitudHash];

        if (string.IsNullOrEmpty(password) || !TryParsear(hashAlmacenado, sal, esperado))
        {
            return ResultadoVerificacionPassword.Incorrecta;
        }

        Span<byte> calculado = stackalloc byte[PoliticaPassword.LongitudHash];
        Rfc2898DeriveBytes.Pbkdf2(password, sal, calculado, PoliticaPassword.IteracionesActuales, Algoritmo);

        return CryptographicOperations.FixedTimeEquals(calculado, esperado)
            ? new ResultadoVerificacionPassword(true, false)
            : ResultadoVerificacionPassword.Incorrecta;
    }

    /// <inheritdoc />
    public bool NecesitaRehash(string? hashAlmacenado) => false;

    /// <inheritdoc />
    public void ValidarPolitica(string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        if (string.IsNullOrWhiteSpace(password))
        {
            throw new ReglaNegocioException("La contraseña no puede estar vacía.");
        }

        if (password.Length < PoliticaPassword.LongitudMinima)
        {
            throw new ReglaNegocioException(
                $"La contraseña debe tener al menos {PoliticaPassword.LongitudMinima} caracteres.");
        }
    }

    private static bool TryParsear(string? hashAlmacenado, Span<byte> sal, Span<byte> hash)
    {
        if (hashAlmacenado is null || hashAlmacenado.Length != LongitudFormato)
        {
            return false;
        }

        string[] segmentos = hashAlmacenado.Split(':');
        return segmentos.Length == 4
            && string.Equals(segmentos[0], PoliticaPassword.Prefijo, StringComparison.Ordinal)
            && string.Equals(segmentos[1], Iteraciones, StringComparison.Ordinal)
            && segmentos[2].Length == LongitudSalBase64
            && segmentos[3].Length == LongitudHashBase64
            && Convert.TryFromBase64String(segmentos[2], sal, out int bytesSal)
            && bytesSal == sal.Length
            && Convert.TryFromBase64String(segmentos[3], hash, out int bytesHash)
            && bytesHash == hash.Length;
    }
}
