using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Rerum.Application.Abstractions;
using Rerum.Domain.Entidades;

namespace Rerum.Infrastructure.Persistence;

/// <summary>
/// Guarda automáticamente un registro en AUDITORIA por cada alta, cambio o
/// baja de datos sensibles. Los campos de contraseña y token se enmascaran.
/// </summary>
public sealed class InterceptorAuditoria : SaveChangesInterceptor
{
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);
    private static readonly string[] EntidadesExcluidas = ["auditoria", "sesion_usuario"];
    private static readonly string[] PropiedadesOcultas = ["password", "token"];

    private readonly IContextoAuditoria _contexto;
    private readonly List<(EntityEntry Entrada, Auditoria Registro)> _pendientes = [];
    private bool _actualizandoIdentificadores;

    public InterceptorAuditoria(IContextoAuditoria contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        _contexto = contexto;
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        if (!_actualizandoIdentificadores)
        {
            AgregarAuditoria(eventData.Context);
        }

        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (!_actualizandoIdentificadores)
        {
            AgregarAuditoria(eventData.Context);
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        ActualizarIdentificadores(eventData.Context);
        return base.SavedChanges(eventData, result);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        await ActualizarIdentificadoresAsync(eventData.Context, cancellationToken).ConfigureAwait(false);
        return await base.SavedChangesAsync(eventData, result, cancellationToken).ConfigureAwait(false);
    }

    private static string? Serializar(PropertyValues valores, bool ocultarSensibles)
    {
        Dictionary<string, object?> datos = new(StringComparer.Ordinal);

        foreach (IProperty propiedad in valores.Properties)
        {
            if (ocultarSensibles && EsPropiedadOculta(propiedad.Name))
            {
                datos[propiedad.Name] = "[OCULTO]";
                continue;
            }

            datos[propiedad.Name] = valores[propiedad];
        }

        return JsonSerializer.Serialize(datos, OpcionesJson);
    }

    private static bool EsPropiedadOculta(string nombre)
        => PropiedadesOcultas.Any(
            oculta => nombre.Contains(oculta, StringComparison.OrdinalIgnoreCase));

    private static string ObtenerIdEntidad(EntityEntry entrada)
    {
        IKey? clave = entrada.Metadata.FindPrimaryKey();

        if (clave is null)
        {
            return string.Empty;
        }

        return string.Join(
            "|",
            clave.Properties.Select(propiedad =>
                Convert.ToString(entrada.Property(propiedad.Name).CurrentValue, CultureInfo.InvariantCulture)));
    }

    private void ActualizarIdentificadores(DbContext? contexto)
    {
        if (contexto is null || _actualizandoIdentificadores || _pendientes.Count == 0)
        {
            return;
        }

        List<(EntityEntry Entrada, Auditoria Registro)> pendientes = [.. _pendientes];
        _pendientes.Clear();

        bool cambios = ActualizarRegistros(pendientes);

        if (!cambios)
        {
            return;
        }

        _actualizandoIdentificadores = true;

        try
        {
            contexto.SaveChanges();
        }
        finally
        {
            _actualizandoIdentificadores = false;
        }
    }

    private async Task ActualizarIdentificadoresAsync(
        DbContext? contexto,
        CancellationToken cancellationToken)
    {
        if (contexto is null || _actualizandoIdentificadores || _pendientes.Count == 0)
        {
            return;
        }

        List<(EntityEntry Entrada, Auditoria Registro)> pendientes = [.. _pendientes];
        _pendientes.Clear();

        bool cambios = ActualizarRegistros(pendientes);

        if (!cambios)
        {
            return;
        }

        _actualizandoIdentificadores = true;

        try
        {
            await contexto.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _actualizandoIdentificadores = false;
        }
    }

    private static bool ActualizarRegistros(
        List<(EntityEntry Entrada, Auditoria Registro)> pendientes)
    {
        bool cambios = false;

        foreach ((EntityEntry entrada, Auditoria registro) in pendientes)
        {
            string id = ObtenerIdEntidad(entrada);

            if (!string.IsNullOrEmpty(id)
                && !string.Equals(registro.IdEntidad, id, StringComparison.Ordinal))
            {
                registro.IdEntidad = id;
                cambios = true;
            }
        }

        return cambios;
    }

    private void AgregarAuditoria(DbContext? contexto)
    {
        if (contexto is null)
        {
            return;
        }

        List<EntityEntry> cambios = contexto.ChangeTracker
            .Entries()
            .Where(entrada => entrada.State is EntityState.Added
                or EntityState.Modified
                or EntityState.Deleted)
            .ToList();

        List<Auditoria> registros = [];

        foreach (EntityEntry entrada in cambios)
        {
            string? entidad = entrada.Metadata.GetTableName();

            if (string.IsNullOrWhiteSpace(entidad)
                || EntidadesExcluidas.Contains(entidad, StringComparer.Ordinal))
            {
                continue;
            }

            Auditoria registro = new()
            {
                IdUsuario = _contexto.IdUsuario,
                Entidad = entidad,
                IdEntidad = ObtenerIdEntidad(entrada),
                DireccionIp = _contexto.DireccionIp,
                Equipo = _contexto.Equipo,
                FechaHora = DateTimeOffset.UtcNow
            };

            switch (entrada.State)
            {
                case EntityState.Added:
                    registro.Accion = "CREAR";
                    registro.DatosDespues = Serializar(entrada.CurrentValues, ocultarSensibles: true);
                    _pendientes.Add((entrada, registro));
                    break;

                case EntityState.Modified:
                    registro.Accion = "ACTUALIZAR";
                    registro.DatosAntes = Serializar(entrada.OriginalValues, ocultarSensibles: true);
                    registro.DatosDespues = Serializar(entrada.CurrentValues, ocultarSensibles: true);
                    break;

                case EntityState.Deleted:
                    registro.Accion = "ELIMINAR";
                    registro.DatosAntes = Serializar(entrada.OriginalValues, ocultarSensibles: true);
                    break;

                default:
                    break;
            }

            registros.Add(registro);
        }

        if (registros.Count > 0)
        {
            contexto.Set<Auditoria>().AddRange(registros);
        }
    }
}

/// <summary>Datos mutables de la petición que alimentan la auditoría.</summary>
public sealed class ContextoAuditoria : IContextoAuditoria
{
    public int? IdUsuario { get; set; }

    public string? DireccionIp { get; set; }

    public string? Equipo { get; set; }
}
