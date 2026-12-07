namespace Rerum.Application.Abstractions;

/// <summary>
/// Datos de la petición actual que se guardan en la auditoría automática.
/// La capa de autenticación los completa antes de guardar cambios.
/// </summary>
public interface IContextoAuditoria
{
    int? IdUsuario { get; }

    string? DireccionIp { get; }

    string? Equipo { get; }
}
