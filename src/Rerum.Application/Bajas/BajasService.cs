using System.Globalization;
using Rerum.Application.Abstractions;
using Rerum.Application.Configuration;
using Rerum.Application.Operaciones;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Domain.Reglas;

namespace Rerum.Application.Bajas;

public sealed class BajasService : IBajasService
{
    private const int MaximoMotivo = 100;
    private const int MaximoJustificacion = 2000;

    private readonly IUnidadDeTrabajo _unidad;
    private readonly IContextoUsuario _identidad;
    private readonly TimeProvider _reloj;
    private readonly ZonaHorariaRerum _zona;
    private readonly BajaFisicaOptions _opciones;

    public BajasService(
        IUnidadDeTrabajo unidad,
        IContextoUsuario identidad,
        TimeProvider reloj,
        ZonaHorariaRerum zona,
        BajaFisicaOptions opciones)
    {
        ArgumentNullException.ThrowIfNull(unidad);
        ArgumentNullException.ThrowIfNull(identidad);
        ArgumentNullException.ThrowIfNull(reloj);
        ArgumentNullException.ThrowIfNull(zona);
        ArgumentNullException.ThrowIfNull(opciones);

        _unidad = unidad;
        _identidad = identidad;
        _reloj = reloj;
        _zona = zona;
        _opciones = opciones;
    }

    public async Task<IReadOnlyList<BajaResultado>> ListarAsync(
        FiltroBajas filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        AccesoOperaciones.Lectura(_identidad);

        TipoBaja? tipo = string.IsNullOrWhiteSpace(filtro.Tipo) ? null : ParsearTipo(filtro.Tipo);
        EstadoAprobacion? estado = string.IsNullOrWhiteSpace(filtro.EstadoAprobacion)
            ? null
            : EnumDb.DesdeCodigo<EstadoAprobacion>(filtro.EstadoAprobacion.Trim().ToUpperInvariant());
        string? texto = string.IsNullOrWhiteSpace(filtro.Texto) ? null : filtro.Texto.Trim();

        IReadOnlyList<Baja> bajas = await _unidad.Bajas.ListarAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<int, string> usuarios = await NombresUsuariosAsync(cancellationToken).ConfigureAwait(false);

        return bajas
            .Where(baja => tipo is null || baja.Tipo == tipo)
            .Where(baja => estado is null || baja.EstadoAprobacion == estado)
            .Where(baja => filtro.IdAdmin is null || baja.IdAdmin == filtro.IdAdmin)
            .Where(baja => texto is null
                || Contiene(baja.CodigoBarrasSnapshot, texto)
                || Contiene(baja.NombreProductoSnapshot, texto)
                || Contiene(baja.Motivo, texto)
                || Contiene(baja.Justificacion, texto))
            .Where(baja => filtro.Desde is null
                || DateOnly.FromDateTime(_zona.ALocal(baja.FechaBaja).DateTime) >= filtro.Desde)
            .Where(baja => filtro.Hasta is null
                || DateOnly.FromDateTime(_zona.ALocal(baja.FechaBaja).DateTime) <= filtro.Hasta)
            .OrderByDescending(baja => baja.FechaBaja)
            .Select(baja => Mapear(baja, usuarios))
            .ToArray();
    }

    public async Task<BajaResultado> ObtenerAsync(
        int idBaja,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idBaja);
        AccesoOperaciones.Lectura(_identidad);

        Baja baja = await _unidad.Bajas.ObtenerPorIdAsync(idBaja, cancellationToken).ConfigureAwait(false)
            ?? throw new RecursoNoEncontradoException($"No existe la baja {idBaja}.");
        Dictionary<int, string> usuarios = await NombresUsuariosAsync(cancellationToken).ConfigureAwait(false);
        return Mapear(baja, usuarios);
    }

    public async Task<BajaResultado> CrearAsync(
        SolicitudBaja solicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        Usuario usuario = AccesoOperaciones.Escritura(_identidad);
        if (usuario.Rol != RolUsuario.Admin)
        {
            throw new AccesoOperacionDenegadoException("Un asistente no puede dar de baja productos.");
        }

        ReglasAprobacion.ValidarDarBaja(usuario.Rol);

        string codigo = AccesoOperaciones.Codigo(solicitud.CodigoBarras);
        TipoBaja tipo = string.IsNullOrWhiteSpace(solicitud.Tipo) ? TipoBaja.Logica : ParsearTipo(solicitud.Tipo);
        string motivo = AccesoOperaciones.Obligatorio(solicitud.Motivo, "motivo", MaximoMotivo);
        string justificacion = AccesoOperaciones.Obligatorio(
            solicitud.Justificacion,
            "justificación",
            MaximoJustificacion);
        DateTimeOffset ahora = _reloj.GetUtcNow();
        Baja? creada = null;

        await _unidad.IniciarTransaccionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await EfectosInventario.BloquearActivosAsync(_unidad, cancellationToken).ConfigureAwait(false);

            Producto producto = await _unidad.Productos.ObtenerPorIdAsync(codigo, cancellationToken)
                    .ConfigureAwait(false)
                ?? throw new RecursoNoEncontradoException($"No existe el producto {codigo}.");

            if (producto.Estado == EstadoProducto.Baja)
            {
                throw new ConflictoOperacionException($"El producto {codigo} ya está dado de baja.");
            }

            Baja baja = new()
            {
                IdAdmin = usuario.Id,
                CodigoBarrasSnapshot = producto.CodigoBarras,
                NombreProductoSnapshot = producto.Nombre,
                FechaRegistroProducto = producto.FechaRegistro,
                Motivo = motivo,
                Justificacion = justificacion,
                FechaBaja = ahora,
                Tipo = tipo,
                IdAutoriza = usuario.Id,
                EstadoAprobacion = EstadoAprobacion.Aprobada,
                FechaHoraSolicitud = ahora,
                FechaHoraAutorizacion = ahora
            };

            if (tipo == TipoBaja.Fisica)
            {
                int horas = await ResolverHorasBajaFisicaAsync(cancellationToken).ConfigureAwait(false);
                string? motivoRelacion = await _unidad.Productos
                    .ObtenerMotivoRelacionBajaFisicaAsync(producto.CodigoBarras, cancellationToken)
                    .ConfigureAwait(false);
                bool relaciones = producto.Estado == EstadoProducto.Prestado || motivoRelacion is not null;

                baja.CodigoBarras = null;
                try
                {
                    baja.ValidarBajaFisica(producto, ahora, horas, relaciones);
                }
                catch (ReglaNegocioException)
                {
                    string motivoBloqueo = horas == 0 ? "La eliminación definitiva está desactivada."
                        : !relaciones ? $"La eliminación definitiva se permite dentro de las {horas} horas desde el registro del producto."
                        : producto.Estado == EstadoProducto.Prestado ? "El activo figura como prestado."
                        : motivoRelacion ?? "El producto tiene una relación que debe conservarse.";
                    throw new ConflictoOperacionException(
                        motivoBloqueo + " Puede revisar la opción Deshabilitar.",
                        "baja_fisica_no_permitida");
                }

                _unidad.Productos.Eliminar(producto);
            }
            else
            {
                baja.CodigoBarras = producto.CodigoBarras;
                await EfectosInventario.AplicarBajaLogicaAsync(_unidad, producto, usuario.Id, ahora, cancellationToken)
                    .ConfigureAwait(false);
            }

            baja.Validar();
            await _unidad.Bajas.AgregarAsync(baja, cancellationToken).ConfigureAwait(false);
            await _unidad.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);
            await _unidad.ConfirmarTransaccionAsync(cancellationToken).ConfigureAwait(false);
            creada = baja;
        }
        catch
        {
            await _unidad.RevertirTransaccionAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }

        Dictionary<int, string> usuarios = await NombresUsuariosAsync(cancellationToken).ConfigureAwait(false);
        return Mapear(creada!, usuarios);
    }

    private async Task<int> ResolverHorasBajaFisicaAsync(CancellationToken cancellationToken)
    {
        string? valor = await _unidad.Configuracion
            .ObtenerValorAsync(ClavesConfiguracion.BajaFisicaHoras, cancellationToken)
            .ConfigureAwait(false);

        return int.TryParse(valor, NumberStyles.Integer, CultureInfo.InvariantCulture, out int horas) && horas >= 0
            ? horas
            : _opciones.Horas;
    }

    private async Task<Dictionary<int, string>> NombresUsuariosAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<Usuario> usuarios = await _unidad.Usuarios.ListarAsync(cancellationToken).ConfigureAwait(false);
        return usuarios.ToDictionary(usuario => usuario.Id, usuario => usuario.Nombres);
    }

    private static TipoBaja ParsearTipo(string tipo)
    {
        try
        {
            return EnumDb.DesdeCodigo<TipoBaja>(tipo.Trim().ToUpperInvariant());
        }
        catch (ArgumentException)
        {
            throw new ArgumentException("El tipo de baja debe ser FISICA o LOGICA.", nameof(tipo));
        }
    }

    private static bool Contiene(string? valor, string texto)
        => valor is not null && valor.Contains(texto, StringComparison.CurrentCultureIgnoreCase);

    private static BajaResultado Mapear(Baja baja, Dictionary<int, string> usuarios)
        => new(
            baja.Id,
            baja.IdAdmin,
            usuarios.TryGetValue(baja.IdAdmin, out string? admin) ? admin : string.Empty,
            baja.CodigoBarras,
            baja.CodigoBarrasSnapshot,
            baja.NombreProductoSnapshot,
            baja.FechaRegistroProducto,
            baja.Motivo,
            baja.Justificacion,
            baja.FechaBaja,
            baja.Tipo.ACodigo(),
            baja.IdAutoriza,
            baja.IdAutoriza is { } idAutoriza && usuarios.TryGetValue(idAutoriza, out string? autoriza)
                ? autoriza
                : null,
            baja.EstadoAprobacion.ACodigo(),
            baja.FechaHoraSolicitud,
            baja.FechaHoraAutorizacion,
            baja.MotivoRechazo);
}
