namespace Rerum.Application.Trabajadores;

public sealed record FiltroTrabajadores(string? Buscar, int? IdAreaTrabajo, bool? Activo);

public sealed record TrabajadorDetalle(
    int Id,
    int IdAreaTrabajo,
    string AreaTrabajo,
    string Identificacion,
    string Nombres,
    string Contacto,
    bool Activo);

public sealed record GuardarTrabajador(
    int IdAreaTrabajo,
    string Identificacion,
    string Nombres,
    string Contacto,
    bool Activo);

public sealed record AreaTrabajoDetalle(int Id, string Nombre);
