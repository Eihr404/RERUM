using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Rerum.Application.Abstractions;
using Rerum.Application.Auditorias;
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
    private static readonly HashSet<string> CambiosTecnicosDeAcceso = new(StringComparer.Ordinal)
    {
        nameof(Usuario.PasswordHash), nameof(Usuario.DebeCambiarPassword), nameof(Usuario.IntentosFallidos),
        nameof(Usuario.BloqueadoHasta), nameof(Usuario.UltimoAcceso)
    };

    private readonly IContextoAuditoria _contexto;
    private readonly ConditionalWeakTable<DbContext, EstadoGuardado> _estados = new();

    public InterceptorAuditoria(IContextoAuditoria contexto)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        _contexto = contexto;
    }

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        if (eventData.Context is { } contexto && !_estados.GetOrCreateValue(contexto).CompletandoAltas)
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
        if (eventData.Context is { } contexto && !_estados.GetOrCreateValue(contexto).CompletandoAltas)
        {
            AgregarAuditoria(eventData.Context);
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        ActualizarIdentificadores(eventData.Context);
        CompletarGuardado(eventData.Context);
        return base.SavedChanges(eventData, result);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        await ActualizarIdentificadoresAsync(eventData.Context, cancellationToken).ConfigureAwait(false);
        CompletarGuardado(eventData.Context);
        return await base.SavedChangesAsync(eventData, result, cancellationToken).ConfigureAwait(false);
    }

    private static string Serializar(PropertyValues valores)
        => ProteccionAuditoria.Minimizar(JsonSerializer.Serialize(
            valores.Properties.ToDictionary(propiedad => propiedad.Name, propiedad => valores[propiedad]),
            OpcionesJson))!;

    public override void SaveChangesFailed(DbContextErrorEventData eventData)
        => LimpiarPendientes(eventData.Context);

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        LimpiarPendientes(eventData.Context);
        return Task.CompletedTask;
    }

    public override void SaveChangesCanceled(DbContextEventData eventData)
        => LimpiarPendientes(eventData.Context);

    public override Task SaveChangesCanceledAsync(DbContextEventData eventData, CancellationToken cancellationToken = default)
    {
        LimpiarPendientes(eventData.Context);
        return Task.CompletedTask;
    }


    private static string ObtenerIdEntidad(EntityEntry entrada)
    {
        var clave = entrada.Metadata.FindPrimaryKey();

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
        if (contexto is null || !_estados.TryGetValue(contexto, out var estado) || estado.CompletandoAltas || estado.Pendientes.Count == 0)
        {
            return;
        }

        List<(EntityEntry Entrada, Auditoria Registro)> pendientes = [.. estado.Pendientes];
        estado.Pendientes.Clear();

        PrepararAltas(contexto, pendientes);

        estado.CompletandoAltas = true;

        try
        {
            contexto.SaveChanges();
        }
        finally
        {
            estado.CompletandoAltas = false;
        }
    }

    private async Task ActualizarIdentificadoresAsync(
        DbContext? contexto,
        CancellationToken cancellationToken)
    {
        if (contexto is null || !_estados.TryGetValue(contexto, out var estado) || estado.CompletandoAltas || estado.Pendientes.Count == 0)
        {
            return;
        }

        List<(EntityEntry Entrada, Auditoria Registro)> pendientes = [.. estado.Pendientes];
        estado.Pendientes.Clear();

        PrepararAltas(contexto, pendientes);

        estado.CompletandoAltas = true;

        try
        {
            await contexto.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            estado.CompletandoAltas = false;
        }
    }

    private void LimpiarPendientes(DbContext? contexto)
    {
        if (contexto is not null && _estados.TryGetValue(contexto, out var estado))
        {
            estado.Pendientes.Clear();
            foreach (Auditoria registro in estado.Automaticos)
            {
                contexto.Entry(registro).State = EntityState.Detached;
            }

            estado.Automaticos.Clear();
        }
    }

    private void CompletarGuardado(DbContext? contexto)
    {
        if (contexto is not null && _estados.TryGetValue(contexto, out var estado) && !estado.CompletandoAltas)
        {
            estado.Automaticos.Clear();
        }
    }

    private sealed class EstadoGuardado
    {
        public List<(EntityEntry Entrada, Auditoria Registro)> Pendientes { get; } = [];
        public List<Auditoria> Automaticos { get; } = [];
        public bool CompletandoAltas { get; set; }
    }


    private void PrepararAltas(DbContext contexto, List<(EntityEntry Entrada, Auditoria Registro)> pendientes)
    {
        foreach ((EntityEntry entrada, Auditoria registro) in pendientes)
        {
            registro.IdEntidad = ObtenerIdEntidad(entrada);
            registro.DatosDespues = Serializar(entrada.CurrentValues);
            contexto.Set<Auditoria>().Add(registro);
            _estados.GetOrCreateValue(contexto).Automaticos.Add(registro);
        }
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
        var eventosAcceso = contexto.ChangeTracker.Entries<Auditoria>()
            .Where(e => e.State == EntityState.Added && e.Entity.Entidad == "ADMINISTRACION"
                && e.Entity.Accion is "LOGIN" or "LOGIN_FALLIDO" or "LOGIN_RECHAZADO" or "CAMBIO_PASSWORD")
            .Select(e => e.Entity.IdEntidad).ToHashSet(StringComparer.Ordinal);

        foreach (EntityEntry entrada in cambios)
        {
            string? entidad = entrada.Metadata.GetTableName();

            if (string.IsNullOrWhiteSpace(entidad)
                || EntidadesExcluidas.Contains(entidad, StringComparer.Ordinal)
                || EsCambioTecnicoAuditado(entrada, eventosAcceso))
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
                    _estados.GetOrCreateValue(contexto).Pendientes.Add((entrada, registro));
                    continue;

                case EntityState.Modified:
                    registro.Accion = "ACTUALIZAR";
                    registro.DatosAntes = Serializar(entrada.OriginalValues);
                    registro.DatosDespues = Serializar(entrada.CurrentValues);
                    break;

                case EntityState.Deleted:
                    registro.Accion = "ELIMINAR";
                    registro.DatosAntes = Serializar(entrada.OriginalValues);
                    break;

                default:
                    break;
            }

            registros.Add(registro);
        }

        if (registros.Count > 0)
        {
            contexto.Set<Auditoria>().AddRange(registros);
            _estados.GetOrCreateValue(contexto).Automaticos.AddRange(registros);
        }
    }

    private static bool EsCambioTecnicoAuditado(EntityEntry entrada, HashSet<string?> eventosAcceso)
        => entrada is { Entity: Usuario, State: EntityState.Modified }
            && eventosAcceso.Contains(ObtenerIdEntidad(entrada))
            && entrada.Properties.All(propiedad => Equals(propiedad.OriginalValue, propiedad.CurrentValue)
                || CambiosTecnicosDeAcceso.Contains(propiedad.Metadata.Name));
}

/// <summary>Datos mutables de la petición que alimentan la auditoría.</summary>
public sealed class ContextoAuditoria : IContextoAuditoria
{
    public int? IdUsuario { get; set; }

    public string? DireccionIp { get; set; }

    public string? Equipo { get; set; }
}
