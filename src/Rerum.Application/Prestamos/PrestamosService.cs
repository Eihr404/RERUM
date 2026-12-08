using System.Globalization;
using Rerum.Application.Abstractions;
using Rerum.Application.Configuration;
using Rerum.Application.Operaciones;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;
using Rerum.Domain.Reglas;
using Rerum.Domain.ValueObjects;

namespace Rerum.Application.Prestamos;

public sealed class PrestamosService : IPrestamosService
{
    private const int MaximoActivosPorPrestamo = 50;
    private const string FormatoHora = "HH:mm";

    private static readonly string[] EstadosFiltro =
    [
        EstadoPrestamoCodigo.Pendiente.ACodigo(),
        EstadoPrestamoCodigo.Atrasado.ACodigo(),
        EstadoPrestamoCodigo.Finalizado.ACodigo()
    ];

    private readonly IUnidadDeTrabajo _unidad;
    private readonly IContextoUsuario _identidad;
    private readonly TimeProvider _reloj;
    private readonly ZonaHorariaRerum _zona;
    private readonly PrestamosOptions _opciones;
    private readonly RutasServidor _rutas;
    private readonly IComprobadorArchivos _archivos;
    private readonly IAlmacenDocumental? _almacen;

    public PrestamosService(
        IUnidadDeTrabajo unidad,
        IContextoUsuario identidad,
        TimeProvider reloj,
        ZonaHorariaRerum zona,
        PrestamosOptions opciones,
        RutasServidor rutas,
        IComprobadorArchivos archivos, IAlmacenDocumental? almacen = null)
    {
        ArgumentNullException.ThrowIfNull(unidad);
        ArgumentNullException.ThrowIfNull(identidad);
        ArgumentNullException.ThrowIfNull(reloj);
        ArgumentNullException.ThrowIfNull(zona);
        ArgumentNullException.ThrowIfNull(opciones);
        ArgumentNullException.ThrowIfNull(rutas);
        ArgumentNullException.ThrowIfNull(archivos);

        _unidad = unidad;
        _identidad = identidad;
        _reloj = reloj;
        _zona = zona;
        _opciones = opciones;
        _rutas = rutas;
        _archivos = archivos;
        _almacen = almacen;
    }

    public async Task<IReadOnlyList<PrestamoResultado>> ListarAsync(
        FiltroPrestamos filtro,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        AccesoOperaciones.Lectura(_identidad);

        string? estado = NormalizarFiltro(filtro.Estado);
        if (estado is not null && !EstadosFiltro.Contains(estado, StringComparer.Ordinal))
        {
            throw new ArgumentException(
                "El estado debe ser PENDIENTE, ATRASADO o FINALIZADO.", nameof(filtro));
        }

        string? estadoAprobacion = NormalizarFiltro(filtro.EstadoAprobacion);
        if (estadoAprobacion is not null)
        {
            _ = EnumDb.DesdeCodigo<EstadoAprobacion>(estadoAprobacion);
        }

        string? codigo = NormalizarFiltro(filtro.Codigo);
        Contexto contexto = await CargarContextoAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<Prestamo> prestamos = await _unidad.Prestamos.ListarConDetallesAsync(cancellationToken)
            .ConfigureAwait(false);

        return prestamos
            .Select(prestamo => (Prestamo: prestamo, Resultado: Mapear(prestamo, contexto)))
            .Where(par => estado is null || par.Resultado.EstadoPrestamo == estado)
            .Where(par => estadoAprobacion is null || par.Resultado.EstadoAprobacion == estadoAprobacion)
            .Where(par => filtro.IdTrabajador is null || par.Prestamo.IdTrabajador == filtro.IdTrabajador)
            .Where(par => codigo is null || par.Prestamo.Detalles.Any(detalle =>
                detalle.CodigoBarras.Contains(codigo, StringComparison.OrdinalIgnoreCase)))
            .Where(par => filtro.Desde is null
                || DateOnly.FromDateTime(_zona.ALocal(par.Prestamo.FechaHoraSalida).DateTime) >= filtro.Desde)
            .Where(par => filtro.Hasta is null
                || DateOnly.FromDateTime(_zona.ALocal(par.Prestamo.FechaHoraSalida).DateTime) <= filtro.Hasta)
            .Where(par => filtro.IdCategoria is null || par.Prestamo.Detalles.Any(detalle =>
                contexto.Productos.TryGetValue(detalle.CodigoBarras, out Producto? producto)
                && producto.IdCategoria == filtro.IdCategoria))
            .OrderByDescending(par => par.Prestamo.FechaHoraSolicitud)
            .Select(par => par.Resultado)
            .ToArray();
    }

    public async Task<PrestamoResultado> ObtenerAsync(
        int idPrestamo,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idPrestamo);
        AccesoOperaciones.Lectura(_identidad);

        Prestamo prestamo = await ObtenerPrestamoAsync(idPrestamo, cancellationToken).ConfigureAwait(false);
        Contexto contexto = await CargarContextoAsync(cancellationToken).ConfigureAwait(false);
        return Mapear(prestamo, contexto);
    }

    public async Task<PrestamoResultado> CrearAsync(
        SolicitudPrestamo solicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        Usuario usuario = AccesoOperaciones.Escritura(_identidad);

        if (solicitud.IdTrabajador <= 0)
        {
            throw new ArgumentException("El trabajador es obligatorio.", nameof(solicitud));
        }

        string[] codigos = NormalizarCodigos(solicitud.Codigos);
        DateTimeOffset ahora = _reloj.GetUtcNow();
        Prestamo? creado = null;
        ArchivoPreparado? preparado = null;
        bool confirmacionIniciada = false;
        try
        {
            await EjecutarEnTransaccionAsync(async () =>
            {
                await _unidad.BloquearGestionUsuariosAsync(cancellationToken).ConfigureAwait(false);
                usuario = await Rerum.Application.Movimientos.MovimientosService.ValidarEscrituraAsync(_unidad, _identidad, cancellationToken)
                    .ConfigureAwait(false);
                await EfectosInventario.BloquearActivosAsync(_unidad, cancellationToken).ConfigureAwait(false);

                await _unidad.BloquearOperacionAsync(Rerum.Application.Trabajadores.TrabajadoresService.ClaveGestion, 1, cancellationToken).ConfigureAwait(false);
                Trabajador trabajador = await _unidad.Trabajadores.ObtenerPorIdAsync(solicitud.IdTrabajador, cancellationToken)
                        .ConfigureAwait(false)
                    ?? throw new ArgumentException("El trabajador indicado no existe.", nameof(solicitud));

                if (!trabajador.Activo)
                {
                    throw new ConflictoOperacionException("El trabajador está inactivo y no puede recibir préstamos.");
                }

                EstadoPrestamo pendiente = await EfectosInventario
                    .ObtenerEstadoAsync(_unidad, EstadoPrestamoCodigo.Pendiente, cancellationToken)
                    .ConfigureAwait(false);
                TimeOnly hora = await ResolverHoraLimiteAsync(cancellationToken).ConfigureAwait(false);
                DateTimeOffset salidaLocal = _zona.ALocal(ahora);
                DateTimeOffset? indicada = solicitud.FechaHoraLimite is { } fecha ? _zona.ALocal(fecha) : null;
                DateTimeOffset limite = HoraLimitePrestamo.Calcular(salidaLocal, indicada, hora);
                bool directo = usuario.Rol == RolUsuario.Admin || solicitud.AutorizarAhora == true;
                EstadoAprobacion estadoInicial = directo ? EstadoAprobacion.Aprobada : EstadoAprobacion.Pendiente;

                Prestamo prestamo = new()
                {
                    IdTrabajador = trabajador.Id,
                    IdAdmin = usuario.Id,
                    IdEstado = pendiente.Id,
                    FechaHoraSalida = ahora,
                    FechaHoraLimite = limite.ToUniversalTime(),
                    FechaHoraSolicitud = ahora,
                    EstadoAprobacion = estadoInicial,
                    IdAutoriza = directo ? usuario.Id : null,
                    FechaHoraAutorizacion = estadoInicial == EstadoAprobacion.Aprobada ? ahora : null
                };

                foreach (string codigo in codigos)
                {
                    Producto producto = await _unidad.Productos.ObtenerPorIdAsync(codigo, cancellationToken)
                            .ConfigureAwait(false)
                        ?? throw new ArgumentException($"El producto {codigo} no existe.", nameof(solicitud));

                    prestamo.Detalles.Add(new DetallePrestamo
                    {
                        CodigoBarras = producto.CodigoBarras,
                        Producto = producto,
                        Cantidad = 1
                    });
                }

                prestamo.Validar();

                if (estadoInicial == EstadoAprobacion.Aprobada)
                {
                    await EfectosInventario.MarcarPrestamoAprobadoAsync(_unidad, prestamo, cancellationToken)
                        .ConfigureAwait(false);
                }

                await _unidad.Prestamos.AgregarAsync(prestamo, cancellationToken).ConfigureAwait(false);
                creado = prestamo;
                if (solicitud.Archivo is not null || (directo && usuario.Rol == RolUsuario.Asistente))
                {
                    await _unidad.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);
                    if (solicitud.Archivo is { } archivo)
                    {
                        preparado = await (_almacen ?? throw new InvalidOperationException("Almacenamiento documental no registrado."))
                            .PrepararAsync(archivo, cancellationToken).ConfigureAwait(false);
                        var documento = new Documento
                        {
                            IdPrestamo = prestamo.Id,
                            IdAdmin = usuario.Id,
                            NombreArchivo = preparado.Nombre,
                            Ruta = RutaDocumento.Crear(preparado.Ruta),
                            FechaRegistro = ahora,
                            FechaVerificacion = ahora
                        };
                        documento.Validar();
                        await _unidad.Documentos.AgregarAsync(documento, cancellationToken).ConfigureAwait(false);
                    }

                    if (directo && usuario.Rol == RolUsuario.Asistente)
                    {
                        await _unidad.Auditoria.AgregarAsync(new Auditoria
                        {
                            Accion = "PRESTAMO_AUTOAUTORIZADO",
                            Entidad = "prestamo",
                            IdEntidad = prestamo.Id.ToString(CultureInfo.InvariantCulture),
                            IdUsuario = usuario.Id,
                            FechaHora = ahora
                        }, cancellationToken).ConfigureAwait(false);
                    }
                }
            }, cancellationToken, () => confirmacionIniciada = true).ConfigureAwait(false);
        }
        catch
        {
            if (!confirmacionIniciada && preparado is not null)
            {
                _almacen!.Descartar(preparado);
            }

            throw;
        }

        Contexto contexto = await CargarContextoAsync(cancellationToken).ConfigureAwait(false);
        return Mapear(creado!, contexto);
    }

    public async Task<PrestamoResultado> DevolverAsync(
        int idPrestamo,
        DateTimeOffset? fechaHoraDevolucion,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idPrestamo);
        AccesoOperaciones.Escritura(_identidad);

        DateTimeOffset ahora = _reloj.GetUtcNow();
        DateTimeOffset fecha = (fechaHoraDevolucion ?? ahora).ToUniversalTime();
        if (fecha > ahora.AddMinutes(5))
        {
            throw new ArgumentException(
                "La fecha y hora de devolución no puede ser futura.", nameof(fechaHoraDevolucion));
        }

        Prestamo? devuelto = null;
        await EjecutarEnTransaccionAsync(async () =>
        {
            await EfectosInventario.BloquearActivosAsync(_unidad, cancellationToken).ConfigureAwait(false);

            Prestamo prestamo = await ObtenerPrestamoAsync(idPrestamo, cancellationToken).ConfigureAwait(false);
            EstadoPrestamo finalizado = await EfectosInventario
                .ObtenerEstadoAsync(_unidad, EstadoPrestamoCodigo.Finalizado, cancellationToken)
                .ConfigureAwait(false);

            if (prestamo.EstadoAprobacion != EstadoAprobacion.Aprobada)
            {
                throw new ConflictoOperacionException("Solo se puede devolver un préstamo aprobado.");
            }

            if (prestamo.EstaDevuelto || prestamo.IdEstado == finalizado.Id)
            {
                throw new ConflictoOperacionException("El préstamo ya está finalizado.");
            }

            prestamo.RegistrarDevolucion(fecha, finalizado.Id);
            await EfectosInventario.LiberarActivosAsync(_unidad, prestamo, cancellationToken).ConfigureAwait(false);
            devuelto = prestamo;
        }, cancellationToken).ConfigureAwait(false);

        Contexto contexto = await CargarContextoAsync(cancellationToken).ConfigureAwait(false);
        return Mapear(devuelto!, contexto);
    }

    public async Task<IReadOnlyList<DocumentoResultado>> ListarDocumentosAsync(
        int idPrestamo,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idPrestamo);
        Usuario usuario = AccesoOperaciones.Lectura(_identidad);

        await ValidarAccesoDocumentalAsync(idPrestamo, usuario, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<Documento> documentos = await _unidad.Documentos.ListarPorPrestamoAsync(idPrestamo, cancellationToken)
            .ConfigureAwait(false);
        Dictionary<int, string> usuarios = await NombresUsuariosAsync(cancellationToken).ConfigureAwait(false);

        return documentos.Select(documento => MapearDocumento(documento, usuarios)).ToArray();
    }

    public async Task<DocumentoResultado> AgregarDocumentoAsync(
        int idPrestamo,
        SolicitudDocumentoPrestamo solicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idPrestamo);
        ArgumentNullException.ThrowIfNull(solicitud);
        Usuario usuario = AccesoOperaciones.Escritura(_identidad);

        await ValidarAccesoDocumentalAsync(idPrestamo, usuario, cancellationToken).ConfigureAwait(false);
        string nombre = AccesoOperaciones.Obligatorio(solicitud.NombreArchivo, "nombre del archivo", 255);
        string? descripcion = AccesoOperaciones.Opcional(solicitud.Descripcion, "descripción", 300);
        RutaDocumento ruta = CrearRutaExistente(solicitud.Ruta);
        DateTimeOffset ahora = _reloj.GetUtcNow();

        Documento documento = new()
        {
            IdPrestamo = idPrestamo,
            NombreArchivo = nombre,
            Ruta = ruta,
            Estado = EstadoArchivo.Disponible,
            FechaVerificacion = ahora,
            Descripcion = descripcion,
            FechaRegistro = ahora,
            IdAdmin = usuario.Id
        };
        documento.Validar();

        await _unidad.Documentos.AgregarAsync(documento, cancellationToken).ConfigureAwait(false);
        await _unidad.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);

        Dictionary<int, string> usuarios = await NombresUsuariosAsync(cancellationToken).ConfigureAwait(false);
        return MapearDocumento(documento, usuarios);
    }

    public async Task<DocumentoResultado> ActualizarDocumentoAsync(
        int idPrestamo,
        int idDocumento,
        SolicitudDocumentoPrestamo solicitud,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idPrestamo);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idDocumento);
        ArgumentNullException.ThrowIfNull(solicitud);
        Usuario usuario = AccesoOperaciones.Escritura(_identidad);

        await ValidarAccesoDocumentalAsync(idPrestamo, usuario, cancellationToken).ConfigureAwait(false);

        Documento documento = await _unidad.Documentos.ObtenerPorIdAsync(idDocumento, cancellationToken)
                .ConfigureAwait(false)
            ?? throw new RecursoNoEncontradoException($"No existe el documento {idDocumento}.");

        if (documento.IdPrestamo != idPrestamo)
        {
            throw new RecursoNoEncontradoException(
                $"El documento {idDocumento} no pertenece al préstamo {idPrestamo}.");
        }

        string nombre = AccesoOperaciones.Obligatorio(solicitud.NombreArchivo, "nombre del archivo", 255);
        string? descripcion = AccesoOperaciones.Opcional(solicitud.Descripcion, "descripción", 300);
        RutaDocumento ruta = CrearRutaExistente(solicitud.Ruta);

        if (RutasDocumentales.EsAdministrada(documento.Ruta.Valor))
        {
            throw new ConflictoOperacionException("La ubicación de un archivo administrado no se puede cambiar por una referencia.");
        }

        documento.ReasignarRuta(ruta, nombre, _reloj.GetUtcNow());
        documento.Descripcion = descripcion ?? documento.Descripcion;
        _unidad.Documentos.Actualizar(documento);
        await _unidad.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);

        Dictionary<int, string> usuarios = await NombresUsuariosAsync(cancellationToken).ConfigureAwait(false);
        return MapearDocumento(documento, usuarios);
    }

    public async Task<IReadOnlyList<DocumentoResultado>> VerificarDocumentosAsync(
        int idPrestamo,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idPrestamo);
        Usuario usuario = AccesoOperaciones.Escritura(_identidad);

        await ValidarAccesoDocumentalAsync(idPrestamo, usuario, cancellationToken).ConfigureAwait(false);
        string raiz = RaizDocumentos();
        IReadOnlyList<Documento> documentos = await _unidad.Documentos.ListarPorPrestamoAsync(idPrestamo, cancellationToken)
            .ConfigureAwait(false);
        DateTimeOffset ahora = _reloj.GetUtcNow();

        foreach (Documento documento in documentos)
        {
            bool existe;
            try
            {
                existe = _archivos.Existe(documento.Ruta.Resolver(raiz));
            }
            catch (ReglaNegocioException)
            {
                existe = false;
            }

            documento.MarcarVerificacion(existe, ahora);
            _unidad.Documentos.Actualizar(documento);
        }

        await _unidad.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);

        Dictionary<int, string> usuarios = await NombresUsuariosAsync(cancellationToken).ConfigureAwait(false);
        return documentos.Select(documento => MapearDocumento(documento, usuarios)).ToArray();
    }

    private async Task ValidarAccesoDocumentalAsync(int idPrestamo, Usuario usuario, CancellationToken ct)
    {
        var prestamo = await ObtenerPrestamoAsync(idPrestamo, ct).ConfigureAwait(false);
        if (usuario.Rol != RolUsuario.Admin && prestamo.IdAdmin != usuario.Id)
        {
            throw new RecursoNoEncontradoException("No existe el préstamo.");
        }
    }

    public async Task<string> ObtenerHoraLimiteAsync(CancellationToken cancellationToken = default)
    {
        AccesoOperaciones.Lectura(_identidad);
        TimeOnly hora = await ResolverHoraLimiteAsync(cancellationToken).ConfigureAwait(false);
        return hora.ToString(FormatoHora, CultureInfo.InvariantCulture);
    }

    public async Task<string> CambiarHoraLimiteAsync(
        string hora,
        CancellationToken cancellationToken = default)
    {
        Usuario usuario = AccesoOperaciones.Administrador(_identidad);
        if (!usuario.EsPresidente)
        {
            throw new AccesoOperacionDenegadoException(
                "Solo la cuenta del presidente puede cambiar la hora límite de préstamo.");
        }

        if (!TimeOnly.TryParseExact(
                hora?.Trim(),
                FormatoHora,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out TimeOnly nueva))
        {
            throw new ArgumentException("La hora debe tener el formato HH:mm, por ejemplo 17:30.", nameof(hora));
        }

        string valor = nueva.ToString(FormatoHora, CultureInfo.InvariantCulture);
        DateTimeOffset ahora = _reloj.GetUtcNow();
        Configuracion? configuracion = await _unidad.Configuracion
            .ObtenerPorIdAsync(ClavesConfiguracion.HoraLimitePrestamo, cancellationToken)
            .ConfigureAwait(false);

        if (configuracion is null)
        {
            configuracion = new Configuracion
            {
                Clave = ClavesConfiguracion.HoraLimitePrestamo,
                Valor = valor,
                Descripcion = "Hora límite de devolución de préstamos.",
                IdUsuarioModifica = usuario.Id,
                FechaHora = ahora
            };
            await _unidad.Configuracion.AgregarAsync(configuracion, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            configuracion.Valor = valor;
            configuracion.IdUsuarioModifica = usuario.Id;
            configuracion.FechaHora = ahora;
            _unidad.Configuracion.Actualizar(configuracion);
        }

        await _unidad.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);
        return valor;
    }

    private async Task<TimeOnly> ResolverHoraLimiteAsync(CancellationToken cancellationToken)
    {
        string? valor = await _unidad.Configuracion
            .ObtenerValorAsync(ClavesConfiguracion.HoraLimitePrestamo, cancellationToken)
            .ConfigureAwait(false);

        if (IntentarHora(valor, out TimeOnly configurada))
        {
            return configurada;
        }

        return IntentarHora(_opciones.HoraLimite, out TimeOnly opcion) ? opcion : HoraLimitePrestamo.HoraPorDefecto;
    }

    private static bool IntentarHora(string? valor, out TimeOnly hora)
        => TimeOnly.TryParseExact(
            valor?.Trim(),
            FormatoHora,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out hora);

    private RutaDocumento CrearRutaExistente(string? rutaTexto)
    {
        if (string.IsNullOrWhiteSpace(rutaTexto))
        {
            throw new ArgumentException("La ruta del documento es obligatoria.", nameof(rutaTexto));
        }

        if (rutaTexto.Length > 1000)
        {
            throw new ArgumentException("La ruta del documento admite hasta 1000 caracteres.", nameof(rutaTexto));
        }

        RutaDocumento ruta = RutaDocumento.Crear(rutaTexto);
        if (RutasDocumentales.EsAdministrada(ruta.Valor))
        {
            throw new ConflictoOperacionException("Use la carga autenticada para adjuntar un archivo administrado.");
        }

        string completa = ruta.Resolver(RaizDocumentos());
        if (!_archivos.Existe(completa))
        {
            throw new ConflictoOperacionException(
                $"No se encontró el archivo '{ruta.Valor}' en la carpeta compartida de documentos.");
        }

        return ruta;
    }

    private string RaizDocumentos()
    {
        if (string.IsNullOrWhiteSpace(_rutas.Documentos))
        {
            throw new ConflictoOperacionException("La carpeta compartida de documentos no está configurada.");
        }

        return _rutas.Documentos;
    }

    private async Task<Prestamo> ObtenerPrestamoAsync(int idPrestamo, CancellationToken cancellationToken)
    {
        return await _unidad.Prestamos.ObtenerConDetallesAsync(idPrestamo, cancellationToken).ConfigureAwait(false)
            ?? throw new RecursoNoEncontradoException($"No existe el préstamo {idPrestamo}.");
    }

    private async Task EjecutarEnTransaccionAsync(Func<Task> accion, CancellationToken cancellationToken, Action? antesConfirmar = null)
    {
        await _unidad.IniciarTransaccionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await accion().ConfigureAwait(false);
            await _unidad.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);
            antesConfirmar?.Invoke();
            await _unidad.ConfirmarTransaccionAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await _unidad.RevertirTransaccionAsync(CancellationToken.None).ConfigureAwait(false);
            throw;
        }
    }

    private async Task<Contexto> CargarContextoAsync(CancellationToken cancellationToken)
    {
        Dictionary<int, string> usuarios = await NombresUsuariosAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<Trabajador> trabajadores = await _unidad.Trabajadores.ListarAsync(cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<Producto> productos = await _unidad.Productos.ListarAsync(cancellationToken)
            .ConfigureAwait(false);
        EstadoPrestamo finalizado = await EfectosInventario
            .ObtenerEstadoAsync(_unidad, EstadoPrestamoCodigo.Finalizado, cancellationToken)
            .ConfigureAwait(false);

        return new Contexto(
            usuarios,
            trabajadores.ToDictionary(trabajador => trabajador.Id, trabajador => trabajador.Nombres),
            productos.ToDictionary(producto => producto.CodigoBarras, StringComparer.OrdinalIgnoreCase),
            finalizado.Id,
            _reloj.GetUtcNow());
    }

    private async Task<Dictionary<int, string>> NombresUsuariosAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<Usuario> usuarios = await _unidad.Usuarios.ListarAsync(cancellationToken).ConfigureAwait(false);
        return usuarios.ToDictionary(usuario => usuario.Id, usuario => usuario.Nombres);
    }

    private static PrestamoResultado Mapear(Prestamo prestamo, Contexto contexto)
    {
        string estado = EstadoCalculado(prestamo, contexto.IdFinalizado, contexto.Ahora);
        return new PrestamoResultado(
            prestamo.Id,
            prestamo.IdTrabajador,
            Nombre(contexto.Trabajadores, prestamo.IdTrabajador),
            prestamo.IdAdmin,
            Nombre(contexto.Usuarios, prestamo.IdAdmin),
            prestamo.IdEstado,
            estado,
            prestamo.FechaHoraSalida,
            prestamo.FechaHoraLimite,
            prestamo.FechaHoraDevolucion,
            prestamo.IdAutoriza,
            prestamo.IdAutoriza is { } idAutoriza ? Nombre(contexto.Usuarios, idAutoriza) : null,
            prestamo.EstadoAprobacion.ACodigo(),
            prestamo.FechaHoraSolicitud,
            prestamo.FechaHoraAutorizacion,
            prestamo.MotivoRechazo,
            estado == EstadoPrestamoCodigo.Atrasado.ACodigo(),
            prestamo.Detalles
                .Select(detalle => new DetallePrestamoResultado(
                    detalle.CodigoBarras,
                    contexto.Productos.TryGetValue(detalle.CodigoBarras, out Producto? producto)
                        ? producto.Nombre
                        : detalle.CodigoBarras,
                    detalle.Cantidad))
                .ToArray());
    }

    private static string EstadoCalculado(Prestamo prestamo, int idFinalizado, DateTimeOffset ahora)
    {
        if (prestamo.EstaDevuelto
            || prestamo.IdEstado == idFinalizado
            || prestamo.EstadoAprobacion == EstadoAprobacion.Rechazada)
        {
            return EstadoPrestamoCodigo.Finalizado.ACodigo();
        }

        return prestamo.EstadoAprobacion == EstadoAprobacion.Aprobada && prestamo.EstaAtrasado(ahora)
            ? EstadoPrestamoCodigo.Atrasado.ACodigo()
            : EstadoPrestamoCodigo.Pendiente.ACodigo();
    }

    private static DocumentoResultado MapearDocumento(Documento documento, Dictionary<int, string> usuarios)
        => new(
            documento.Id,
            documento.IdMovimiento,
            documento.IdPrestamo,
            documento.NombreArchivo,
            documento.Ruta.Valor,
            documento.Estado.ACodigo(),
            documento.FechaVerificacion,
            documento.Descripcion,
            documento.FechaRegistro,
            documento.IdAdmin,
            Nombre(usuarios, documento.IdAdmin));

    private static string Nombre(Dictionary<int, string> nombres, int id)
        => nombres.TryGetValue(id, out string? nombre) ? nombre : string.Empty;

    private static string? NormalizarFiltro(string? valor)
    {
        string? limpio = valor?.Trim();
        return string.IsNullOrEmpty(limpio) ? null : limpio.ToUpperInvariant();
    }

    private static string[] NormalizarCodigos(IReadOnlyList<string>? codigos)
    {
        if (codigos is null || codigos.Count == 0)
        {
            throw new ArgumentException("El préstamo debe incluir al menos un activo.", nameof(codigos));
        }

        string[] normalizados = codigos.Select(AccesoOperaciones.Codigo).ToArray();
        if (normalizados.Distinct(StringComparer.Ordinal).Count() != normalizados.Length)
        {
            throw new ArgumentException("El mismo activo aparece más de una vez en el préstamo.", nameof(codigos));
        }

        if (normalizados.Length > MaximoActivosPorPrestamo)
        {
            throw new ArgumentException(
                $"Un préstamo admite hasta {MaximoActivosPorPrestamo} activos.", nameof(codigos));
        }

        return normalizados;
    }

    private sealed record Contexto(
        Dictionary<int, string> Usuarios,
        Dictionary<int, string> Trabajadores,
        Dictionary<string, Producto> Productos,
        int IdFinalizado,
        DateTimeOffset Ahora);
}
