using Rerum.Application.Abstractions;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Application.Trabajadores;

/// <summary>
/// Gestiona trabajadores y áreas de trabajo. Administrador y Asistente
/// consultan; solo un Administrador activo con escritura modifica.
/// </summary>
public sealed class TrabajadoresService : ITrabajadoresService
{
    private const int MaxIdentificacion = 20;
    private const int MaxNombres = 200;
    private const int MaxContacto = 100;
    private const int MaxNombreArea = 50;

    private readonly IUnidadDeTrabajo _unidad;
    private readonly IContextoUsuario _identidad;

    public TrabajadoresService(IUnidadDeTrabajo unidad, IContextoUsuario identidad)
    {
        ArgumentNullException.ThrowIfNull(unidad);
        ArgumentNullException.ThrowIfNull(identidad);

        _unidad = unidad;
        _identidad = identidad;
    }

    public async Task<IReadOnlyList<TrabajadorDetalle>> ListarAsync(
        FiltroTrabajadores filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        ValidarLectura();

        string? buscar = NormalizarOpcional(filtro.Buscar);
        Dictionary<int, string> areas = await ObtenerNombresAreasAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<Trabajador> trabajadores = await _unidad.Trabajadores.ListarAsync(cancellationToken)
            .ConfigureAwait(false);

        return trabajadores
            .Where(trabajador => buscar is null
                || trabajador.Nombres.Contains(buscar, StringComparison.CurrentCultureIgnoreCase)
                || trabajador.Identificacion.Contains(buscar, StringComparison.OrdinalIgnoreCase))
            .Where(trabajador => filtro.IdAreaTrabajo is null || trabajador.IdAreaTrabajo == filtro.IdAreaTrabajo)
            .Where(trabajador => filtro.Activo is null || trabajador.Activo == filtro.Activo)
            .OrderBy(trabajador => trabajador.Nombres, StringComparer.CurrentCultureIgnoreCase)
            .Select(trabajador => Mapear(trabajador, NombreArea(areas, trabajador.IdAreaTrabajo)))
            .ToArray();
    }

    public async Task<TrabajadorDetalle> ObtenerAsync(
        int idTrabajador,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idTrabajador);
        ValidarLectura();

        Trabajador trabajador = await ObtenerTrabajadorExistenteAsync(idTrabajador, cancellationToken)
            .ConfigureAwait(false);
        AreaTrabajo? area = await _unidad.AreasTrabajo.ObtenerPorIdAsync(trabajador.IdAreaTrabajo, cancellationToken)
            .ConfigureAwait(false);

        return Mapear(trabajador, area?.Nombre ?? string.Empty);
    }

    public async Task<TrabajadorDetalle> CrearAsync(
        GuardarTrabajador solicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ValidarEscritura();

        return await EjecutarCambioAsync(async () =>
        {

            Trabajador nuevo = new()
            {
                IdAreaTrabajo = solicitud.IdAreaTrabajo,
                Identificacion = NormalizarIdentificacion(solicitud.Identificacion),
                Nombres = NormalizarObligatorio(solicitud.Nombres, "nombres", MaxNombres),
                Contacto = NormalizarObligatorio(solicitud.Contacto, "contacto", MaxContacto),
                Activo = solicitud.Activo
            };

            AreaTrabajo area = await ObtenerAreaParaTrabajadorAsync(nuevo.IdAreaTrabajo, cancellationToken)
                .ConfigureAwait(false);
            await ValidarIdentificacionUnicaAsync(nuevo.Identificacion, null, cancellationToken)
                .ConfigureAwait(false);
            nuevo.Validar();

            await _unidad.Trabajadores.AgregarAsync(nuevo, cancellationToken).ConfigureAwait(false);
            await _unidad.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);

            return Mapear(nuevo, area.Nombre);
        }, cancellationToken).ConfigureAwait(false);
    }

    public async Task<TrabajadorDetalle> ActualizarAsync(
        int idTrabajador,
        GuardarTrabajador solicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idTrabajador);
        ArgumentNullException.ThrowIfNull(solicitud);
        ValidarEscritura();

        return await EjecutarCambioAsync(async () =>
        {

            Trabajador trabajador = await ObtenerTrabajadorExistenteAsync(idTrabajador, cancellationToken)
                .ConfigureAwait(false);

            string identificacion = NormalizarIdentificacion(solicitud.Identificacion);
            string nombres = NormalizarObligatorio(solicitud.Nombres, "nombres", MaxNombres);
            string contacto = NormalizarObligatorio(solicitud.Contacto, "contacto", MaxContacto);

            AreaTrabajo area = await ObtenerAreaParaTrabajadorAsync(solicitud.IdAreaTrabajo, cancellationToken)
                .ConfigureAwait(false);
            await ValidarIdentificacionUnicaAsync(identificacion, idTrabajador, cancellationToken)
                .ConfigureAwait(false);

            trabajador.IdAreaTrabajo = area.Id;
            trabajador.Identificacion = identificacion;
            trabajador.Nombres = nombres;
            trabajador.Contacto = contacto;
            trabajador.Activo = solicitud.Activo;
            trabajador.Validar();

            _unidad.Trabajadores.Actualizar(trabajador);
            await _unidad.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);

            return Mapear(trabajador, area.Nombre);
        }, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<AreaTrabajoDetalle>> ListarAreasAsync(
        CancellationToken cancellationToken = default)
    {
        ValidarLectura();

        IReadOnlyList<AreaTrabajo> areas = await _unidad.AreasTrabajo.ListarAsync(cancellationToken)
            .ConfigureAwait(false);

        return areas
            .OrderBy(area => area.Nombre, StringComparer.CurrentCultureIgnoreCase)
            .Select(MapearArea)
            .ToArray();
    }

    public async Task<AreaTrabajoDetalle> ObtenerAreaAsync(
        int idArea,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idArea);
        ValidarLectura();

        AreaTrabajo area = await ObtenerAreaExistenteAsync(idArea, cancellationToken).ConfigureAwait(false);
        return MapearArea(area);
    }

    public async Task<AreaTrabajoDetalle> CrearAreaAsync(
        string nombre,
        CancellationToken cancellationToken = default)
    {
        ValidarEscritura();

        return await EjecutarCambioAsync(async () =>
        {

            string limpio = NormalizarObligatorio(nombre, "nombre del área", MaxNombreArea);
            await ValidarNombreAreaUnicoAsync(limpio, null, cancellationToken).ConfigureAwait(false);

            AreaTrabajo nueva = new() { Nombre = limpio };
            await _unidad.AreasTrabajo.AgregarAsync(nueva, cancellationToken).ConfigureAwait(false);
            await _unidad.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);

            return MapearArea(nueva);
        }, cancellationToken).ConfigureAwait(false);
    }

    public async Task<AreaTrabajoDetalle> RenombrarAreaAsync(
        int idArea,
        string nombre,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idArea);
        ValidarEscritura();

        return await EjecutarCambioAsync(async () =>
        {

            AreaTrabajo area = await ObtenerAreaExistenteAsync(idArea, cancellationToken).ConfigureAwait(false);
            string limpio = NormalizarObligatorio(nombre, "nombre del área", MaxNombreArea);
            await ValidarNombreAreaUnicoAsync(limpio, idArea, cancellationToken).ConfigureAwait(false);

            area.Nombre = limpio;
            _unidad.AreasTrabajo.Actualizar(area);
            await _unidad.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);

            return MapearArea(area);
        }, cancellationToken).ConfigureAwait(false);
    }

    public async Task EliminarAreaAsync(
        int idArea,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idArea);
        ValidarEscritura();

        await EjecutarCambioAsync(async () =>
        {

            AreaTrabajo area = await ObtenerAreaExistenteAsync(idArea, cancellationToken).ConfigureAwait(false);
            IReadOnlyList<Trabajador> trabajadores = await _unidad.Trabajadores.ListarAsync(cancellationToken)
                .ConfigureAwait(false);

            if (trabajadores.Any(trabajador => trabajador.IdAreaTrabajo == idArea))
            {
                throw new ReglaTrabajadoresException(
                    "No se puede eliminar esta área porque tiene trabajadores asociados. Reasigne los trabajadores a otra área antes de eliminarla.");
            }

            _unidad.AreasTrabajo.Eliminar(area);
            await _unidad.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }, cancellationToken).ConfigureAwait(false);
    }

    internal const string ClaveGestion = "TRABAJADORES";

    private async Task<T> EjecutarCambioAsync<T>(Func<Task<T>> operacion, CancellationToken cancellationToken)
    {
        await _unidad.IniciarTransaccionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _unidad.BloquearOperacionAsync(ClaveGestion, 1, cancellationToken).ConfigureAwait(false);
            T resultado = await operacion().ConfigureAwait(false);
            await _unidad.ConfirmarTransaccionAsync(cancellationToken).ConfigureAwait(false);
            return resultado;
        }
        catch
        {
            await _unidad.RevertirTransaccionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }


    private async Task<Trabajador> ObtenerTrabajadorExistenteAsync(
        int idTrabajador,
        CancellationToken cancellationToken)
    {
        return await _unidad.Trabajadores.ObtenerPorIdAsync(idTrabajador, cancellationToken).ConfigureAwait(false)
            ?? throw new TrabajadorNoEncontradoException(idTrabajador);
    }

    private async Task<AreaTrabajo> ObtenerAreaExistenteAsync(
        int idArea,
        CancellationToken cancellationToken)
    {
        return await _unidad.AreasTrabajo.ObtenerPorIdAsync(idArea, cancellationToken).ConfigureAwait(false)
            ?? throw new AreaTrabajoNoEncontradaException(idArea);
    }

    private async Task<AreaTrabajo> ObtenerAreaParaTrabajadorAsync(
        int idArea,
        CancellationToken cancellationToken)
    {
        if (idArea <= 0)
        {
            throw new ArgumentException("El área de trabajo es obligatoria.", nameof(idArea));
        }

        return await _unidad.AreasTrabajo.ObtenerPorIdAsync(idArea, cancellationToken).ConfigureAwait(false)
            ?? throw new ArgumentException("El área de trabajo indicada no existe.", nameof(idArea));
    }

    private async Task ValidarIdentificacionUnicaAsync(
        string identificacion,
        int? idExcluir,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<Trabajador> trabajadores = await _unidad.Trabajadores.ListarAsync(cancellationToken)
            .ConfigureAwait(false);

        bool existe = trabajadores.Any(trabajador => trabajador.Id != idExcluir
            && string.Equals(trabajador.Identificacion, identificacion, StringComparison.OrdinalIgnoreCase));

        if (existe)
        {
            throw new TrabajadorDuplicadoException("Ya existe un trabajador con esa identificación.");
        }
    }

    private async Task ValidarNombreAreaUnicoAsync(
        string nombre,
        int? idExcluir,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<AreaTrabajo> areas = await _unidad.AreasTrabajo.ListarAsync(cancellationToken)
            .ConfigureAwait(false);

        bool existe = areas.Any(area => area.Id != idExcluir
            && string.Equals(area.Nombre, nombre, StringComparison.OrdinalIgnoreCase));

        if (existe)
        {
            throw new TrabajadorDuplicadoException("Ya existe un área de trabajo con ese nombre.");
        }
    }

    private async Task<Dictionary<int, string>> ObtenerNombresAreasAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<AreaTrabajo> areas = await _unidad.AreasTrabajo.ListarAsync(cancellationToken)
            .ConfigureAwait(false);
        return areas.ToDictionary(area => area.Id, area => area.Nombre);
    }

    private void ValidarLectura()
    {
        if (_identidad.Usuario is not { Activo: true } usuario
            || (usuario.Rol != RolUsuario.Admin && usuario.Rol != RolUsuario.Asistente))
        {
            throw new TrabajadoresAccesoDenegadoException(
                "Solo un Administrador o Asistente activo puede consultar trabajadores.");
        }
    }

    private void ValidarEscritura()
    {
        if (_identidad.Usuario is not { Activo: true, Rol: RolUsuario.Admin, SoloLectura: false })
        {
            throw new TrabajadoresAccesoDenegadoException(
                "Solo un Administrador activo con permisos de escritura puede modificar trabajadores y áreas.");
        }
    }

    private static string NombreArea(Dictionary<int, string> areas, int idArea)
        => areas.TryGetValue(idArea, out string? nombre) ? nombre : string.Empty;

    private static TrabajadorDetalle Mapear(Trabajador trabajador, string nombreArea)
        => new(
            trabajador.Id,
            trabajador.IdAreaTrabajo,
            nombreArea,
            trabajador.Identificacion,
            trabajador.Nombres,
            trabajador.Contacto,
            trabajador.Activo);

    private static AreaTrabajoDetalle MapearArea(AreaTrabajo area) => new(area.Id, area.Nombre);

    private static string NormalizarIdentificacion(string? valor)
    {
        string limpio = string.Concat((valor ?? string.Empty).Where(caracter => !char.IsWhiteSpace(caracter)))
            .ToUpperInvariant();

        if (limpio.Length == 0)
        {
            throw new ArgumentException("El campo identificación es obligatorio.", nameof(valor));
        }

        if (limpio.Length > MaxIdentificacion)
        {
            throw new ArgumentException(
                $"El campo identificación admite hasta {MaxIdentificacion} caracteres.", nameof(valor));
        }

        if (!limpio.All(caracter => char.IsAsciiLetterOrDigit(caracter) || caracter == '-'))
        {
            throw new ArgumentException(
                "La identificación solo admite letras, números y guiones.", nameof(valor));
        }

        return limpio;
    }

    private static string? NormalizarOpcional(string? valor)
    {
        string? limpio = valor?.Trim();
        return string.IsNullOrEmpty(limpio) ? null : limpio;
    }

    private static string NormalizarObligatorio(string? valor, string campo, int maximo)
    {
        string limpio = valor?.Trim() ?? string.Empty;
        if (limpio.Length == 0)
        {
            throw new ArgumentException($"El campo {campo} es obligatorio.", campo);
        }

        if (limpio.Length > maximo)
        {
            throw new ArgumentException($"El campo {campo} admite hasta {maximo} caracteres.", campo);
        }

        return limpio;
    }
}
