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
    private const int IteracionesMaximas = 5_000_000;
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

        string iteraciones = PoliticaPassword.IteracionesActuales.ToString(CultureInfo.InvariantCulture);
        string salBase64 = Convert.ToBase64String(sal);
        string hashBase64 = Convert.ToBase64String(hash);

        return $"{PoliticaPassword.Prefijo}:{iteraciones}:{salBase64}:{hashBase64}";
    }

    /// <inheritdoc />
    public ResultadoVerificacionPassword Verificar(string? password, string? hashAlmacenado)
    {
        if (string.IsNullOrEmpty(password)
            || !TryParsear(hashAlmacenado, out HashAlmacenado partes))
        {
            return ResultadoVerificacionPassword.Incorrecta;
        }

        byte[] calculado = Rfc2898DeriveBytes.Pbkdf2(
            password,
            partes.Sal,
            partes.Iteraciones,
            Algoritmo,
            partes.Hash.Length);

        if (!CryptographicOperations.FixedTimeEquals(calculado, partes.Hash))
        {
            return ResultadoVerificacionPassword.Incorrecta;
        }

        return new ResultadoVerificacionPassword(true, RequiereRehash(partes));
    }

    /// <inheritdoc />
    public bool NecesitaRehash(string? hashAlmacenado)
        => !TryParsear(hashAlmacenado, out HashAlmacenado partes) || RequiereRehash(partes);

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

    private static bool RequiereRehash(HashAlmacenado partes)
        => partes.Iteraciones != PoliticaPassword.IteracionesActuales
            || partes.Sal.Length != PoliticaPassword.LongitudSal
            || partes.Hash.Length != PoliticaPassword.LongitudHash;

    private static bool TryParsear(string? hashAlmacenado, out HashAlmacenado partes)
    {
        partes = default;

        if (string.IsNullOrWhiteSpace(hashAlmacenado))
        {
            return false;
        }

        string[] segmentos = hashAlmacenado.Split(':');

        if (segmentos.Length != 4
            || !string.Equals(segmentos[0], PoliticaPassword.Prefijo, StringComparison.Ordinal))
        {
            return false;
        }

        if (!int.TryParse(
                segmentos[1],
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out int iteraciones)
            || iteraciones < 1
            || iteraciones > IteracionesMaximas)
        {
            return false;
        }

        if (!TryDecodificar(
                segmentos[2],
                minimo: 1,
                maximo: PoliticaPassword.LongitudSalMaxima,
                out byte[] sal)
            || !TryDecodificar(
                segmentos[3],
                minimo: 1,
                maximo: PoliticaPassword.LongitudHashMaxima,
                out byte[] hash))
        {
            return false;
        }

        partes = new HashAlmacenado(iteraciones, sal, hash);
        return true;
    }

    private static bool TryDecodificar(string texto, int minimo, int maximo, out byte[] bytes)
    {
        bytes = [];

        if (texto.Length == 0)
        {
            return false;
        }

        byte[] buffer = new byte[maximo];

        if (!Convert.TryFromBase64String(texto, buffer, out int escritos)
            || escritos < minimo)
        {
            return false;
        }

        bytes = buffer[..escritos];
        return true;
    }

    private readonly record struct HashAlmacenado(int Iteraciones, byte[] Sal, byte[] Hash);
}
