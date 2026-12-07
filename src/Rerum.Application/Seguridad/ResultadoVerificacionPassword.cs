namespace Rerum.Application.Seguridad;

/// <summary>Resultado de verificar una contraseña contra un hash almacenado.</summary>
public readonly record struct ResultadoVerificacionPassword(bool EsValida, bool NecesitaRehash)
{
    /// <summary>Resultado para una contraseña o un hash que no coinciden.</summary>
    public static ResultadoVerificacionPassword Incorrecta { get; } = new(false, false);
}
