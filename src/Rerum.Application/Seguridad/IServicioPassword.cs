namespace Rerum.Application.Seguridad;

/// <summary>
/// Genera y verifica contraseñas con el formato PBKDF2-HMAC-SHA256 usado por
/// las cuentas iniciales. Nunca guarda ni expone la contraseña en claro.
/// </summary>
public interface IServicioPassword
{
    /// <summary>Genera un hash nuevo con sal aleatoria.</summary>
    string Generar(string password);

    /// <summary>
    /// Verifica una contraseña contra un hash almacenado. Un formato inválido
    /// devuelve un resultado negativo sin lanzar excepciones con datos
    /// sensibles.
    /// </summary>
    ResultadoVerificacionPassword Verificar(string? password, string? hashAlmacenado);

    /// <summary>
    /// Indica si un perfil verificado es candidato a actualizarse. El único
    /// perfil admitido es el vigente. Los formatos inválidos se rechazan.
    /// </summary>
    bool NecesitaRehash(string? hashAlmacenado);

    /// <summary>Valida la política mínima de contraseñas.</summary>
    void ValidarPolitica(string password);
}
