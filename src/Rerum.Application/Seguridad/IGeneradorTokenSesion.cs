namespace Rerum.Application.Seguridad;

/// <summary>
/// Genera tokens opacos de sesión y el hash que se guarda en la base. El token
/// en claro solo se devuelve al cliente y nunca se almacena.
/// </summary>
public interface IGeneradorTokenSesion
{
    /// <summary>Crea un token aleatorio apto para viajar en la cabecera Authorization.</summary>
    string Generar();

    /// <summary>Calcula el hash irreversible que se persiste en SESION_USUARIO.</summary>
    string CalcularHash(string token);
}
