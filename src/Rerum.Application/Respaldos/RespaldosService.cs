using Rerum.Application.Abstractions;
using Rerum.Application.Configuration;
using Rerum.Application.Operaciones;
using Rerum.Domain.Entidades;
using Rerum.Domain.ValueObjects;

namespace Rerum.Application.Respaldos;

public sealed class RespaldosService : IRespaldosService
{
    public const long EspacioMinimoBytes = 100L * 1024 * 1024;
    private const string ClaveBloqueo = "RESPALDOS";

    private readonly IUnidadDeTrabajo _unidad;
    private readonly IContextoUsuario _identidad;
    private readonly TimeProvider _reloj;
    private readonly ZonaHorariaRerum _zona;
    private readonly RutasServidor _rutas;
    private readonly IComprobadorArchivos _archivos;
    private readonly IHerramientasRespaldo _herramientas;

    public RespaldosService(
        IUnidadDeTrabajo unidad,
        IContextoUsuario identidad,
        TimeProvider reloj,
        ZonaHorariaRerum zona,
        RutasServidor rutas,
        IComprobadorArchivos archivos,
        IHerramientasRespaldo herramientas)
    {
        ArgumentNullException.ThrowIfNull(unidad);
        ArgumentNullException.ThrowIfNull(identidad);
        ArgumentNullException.ThrowIfNull(reloj);
        ArgumentNullException.ThrowIfNull(zona);
        ArgumentNullException.ThrowIfNull(rutas);
        ArgumentNullException.ThrowIfNull(archivos);
        ArgumentNullException.ThrowIfNull(herramientas);

        _unidad = unidad;
        _identidad = identidad;
        _reloj = reloj;
        _zona = zona;
        _rutas = rutas;
        _archivos = archivos;
        _herramientas = herramientas;
    }

    public async Task<IReadOnlyList<RespaldoResultado>> ListarAsync(CancellationToken cancellationToken = default)
    {
        AccesoOperaciones.Administrador(_identidad);

        IReadOnlyList<Respaldo> respaldos = await _unidad.Respaldos.ListarAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<int, string> usuarios = await NombresUsuariosAsync(cancellationToken).ConfigureAwait(false);

        return respaldos
            .OrderByDescending(respaldo => respaldo.Numero)
            .Select(respaldo => Mapear(respaldo, usuarios))
            .ToArray();
    }

    public async Task<RespaldoResultado> GenerarAsync(CancellationToken cancellationToken = default)
    {
        Usuario usuario = AccesoOperaciones.Administrador(_identidad);
        Respaldo respaldo = await GenerarInternoAsync(usuario, cancellationToken).ConfigureAwait(false);
        Dictionary<int, string> usuarios = await NombresUsuariosAsync(cancellationToken).ConfigureAwait(false);
        return Mapear(respaldo, usuarios);
    }

    public async Task<VerificacionRespaldoResultado> VerificarAsync(
        int idRespaldo,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idRespaldo);
        AccesoOperaciones.Administrador(_identidad);

        Respaldo respaldo = await ObtenerRespaldoAsync(idRespaldo, cancellationToken).ConfigureAwait(false);
        string ruta = RutaRegistrada(respaldo);
        ResultadoHerramienta resultado = _archivos.Existe(ruta)
            ? await _herramientas.VerificarAsync(ruta, cancellationToken).ConfigureAwait(false)
            : new ResultadoHerramienta(false, $"El archivo {respaldo.NombreArchivo} no existe en la carpeta de respaldos.");

        respaldo.MarcarVerificado(resultado.Exitoso);
        _unidad.Respaldos.Actualizar(respaldo);
        await _unidad.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);

        Dictionary<int, string> usuarios = await NombresUsuariosAsync(cancellationToken).ConfigureAwait(false);
        return new VerificacionRespaldoResultado(Mapear(respaldo, usuarios), resultado.Exitoso, resultado.Mensaje);
    }

    public async Task<ResultadoRestauracionPrueba> RestaurarEnPruebaAsync(
        int idRespaldo,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idRespaldo);
        AccesoOperaciones.Administrador(_identidad);

        Respaldo respaldo = await ObtenerRespaldoAsync(idRespaldo, cancellationToken).ConfigureAwait(false);
        AsegurarArchivo(respaldo);
        ResultadoRestauracionPrueba? resultado = null;

        await _unidad.IniciarTransaccionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _unidad.BloquearOperacionAsync(ClaveBloqueo, 1, cancellationToken).ConfigureAwait(false);
            resultado = await _herramientas.RestaurarEnPruebaAsync(RutaRegistrada(respaldo), cancellationToken)
                .ConfigureAwait(false);

            if (resultado.Exitoso)
            {
                respaldo.MarcarVerificado(true);
                _unidad.Respaldos.Actualizar(respaldo);
                await _unidad.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);
            }

            await _unidad.ConfirmarTransaccionAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await _unidad.RevertirTransaccionAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }

        return resultado!;
    }

    public async Task<RestauracionVigenteResultado> RestaurarSobreVigenteAsync(
        int idRespaldo,
        string? confirmacion,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idRespaldo);
        Usuario usuario = AccesoOperaciones.Administrador(_identidad);

        Respaldo respaldo = await ObtenerRespaldoAsync(idRespaldo, cancellationToken).ConfigureAwait(false);
        if (!string.Equals(confirmacion?.Trim(), respaldo.NombreArchivo, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Para restaurar sobre la base vigente escriba exactamente el nombre {respaldo.NombreArchivo}.",
                nameof(confirmacion));
        }

        AsegurarArchivo(respaldo);
        ResultadoHerramienta verificacion = await _herramientas.VerificarAsync(RutaRegistrada(respaldo), cancellationToken)
            .ConfigureAwait(false);
        if (!verificacion.Exitoso)
        {
            throw new ConflictoOperacionException(
                $"El respaldo {respaldo.NombreArchivo} no es válido y no se restaurará: {verificacion.Mensaje}");
        }

        RespaldoResultado restaurado = Mapear(respaldo, await NombresUsuariosAsync(cancellationToken).ConfigureAwait(false));
        Respaldo previo = await GenerarInternoAsync(usuario, cancellationToken).ConfigureAwait(false);
        Dictionary<int, string> usuarios = await NombresUsuariosAsync(cancellationToken).ConfigureAwait(false);
        RespaldoResultado previoResultado = Mapear(previo, usuarios);

        IReadOnlyList<Respaldo> registros = await _unidad.Respaldos.ListarAsync(cancellationToken).ConfigureAwait(false);
        RegistroRespaldo[] conservar = registros
            .Select(registro => new RegistroRespaldo(
                registro.Numero,
                registro.NombreArchivo,
                registro.Ruta,
                registro.FechaHora,
                registro.TamanoBytes,
                registro.IdAdmin,
                registro.Verificado))
            .ToArray();

        ResultadoHerramienta resultado = await _herramientas
            .RestaurarSobreVigenteAsync(RutaRegistrada(respaldo), conservar, cancellationToken)
            .ConfigureAwait(false);

        if (!resultado.Exitoso)
        {
            throw new ConflictoOperacionException(
                $"No se pudo restaurar {respaldo.NombreArchivo}; el resultado de la operación no se pudo confirmar. Antes de intentarlo se "
                + $"generó el respaldo {previo.NombreArchivo}. Detalle: {resultado.Mensaje}");
        }

        return new RestauracionVigenteResultado(
            restaurado,
            previoResultado,
            $"Se restauró {respaldo.NombreArchivo}. El estado anterior quedó en {previo.NombreArchivo}. "
            + "Las sesiones abiertas pueden cerrarse; vuelva a iniciar sesión.");
    }

    private async Task<Respaldo> GenerarInternoAsync(Usuario usuario, CancellationToken cancellationToken)
    {
        string carpeta = _rutas.Respaldos;
        if (string.IsNullOrWhiteSpace(carpeta))
        {
            throw new ConflictoOperacionException("La carpeta de respaldos no está configurada.");
        }

        _archivos.AsegurarCarpeta(carpeta);
        long? libre = _archivos.EspacioLibre(carpeta);
        if (libre is not null && libre < EspacioMinimoBytes)
        {
            throw new ConflictoOperacionException(
                "No hay espacio suficiente en la carpeta de respaldos (se requieren al menos 100 MB libres).");
        }

        DateTimeOffset ahora = _reloj.GetUtcNow();
        Respaldo? respaldo = null;

        await _unidad.IniciarTransaccionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _unidad.BloquearOperacionAsync(ClaveBloqueo, 1, cancellationToken).ConfigureAwait(false);

            int numero = await _unidad.Respaldos.ObtenerUltimoNumeroAsync(cancellationToken).ConfigureAwait(false) + 1;
            string nombre = NombreRespaldo.Crear(numero, _zona.ALocal(ahora)).Valor;
            string ruta = Path.Combine(carpeta, nombre);

            if (_archivos.Existe(ruta))
            {
                throw new ConflictoOperacionException($"Ya existe el archivo {nombre} en la carpeta de respaldos.");
            }

            ResultadoHerramienta generado = await _herramientas.GenerarAsync(ruta, cancellationToken)
                .ConfigureAwait(false);
            if (!generado.Exitoso)
            {
                throw new ConflictoOperacionException($"No se pudo generar el respaldo: {generado.Mensaje}");
            }

            long tamano = _archivos.Tamano(ruta);
            if (tamano <= 0)
            {
                throw new ConflictoOperacionException("El respaldo generado está vacío.");
            }

            ResultadoHerramienta verificado = await _herramientas.VerificarAsync(ruta, cancellationToken)
                .ConfigureAwait(false);

            respaldo = new Respaldo
            {
                Numero = numero,
                NombreArchivo = nombre,
                Ruta = ruta,
                FechaHora = ahora,
                TamanoBytes = tamano,
                IdAdmin = usuario.Id,
                Verificado = verificado.Exitoso
            };
            respaldo.Validar();

            await _unidad.Respaldos.AgregarAsync(respaldo, cancellationToken).ConfigureAwait(false);
            await _unidad.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);
            await _unidad.ConfirmarTransaccionAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await _unidad.RevertirTransaccionAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }

        return respaldo!;
    }

    private string RutaRegistrada(Respaldo respaldo)
    {
        string nombre = respaldo.NombreArchivo;
        if (string.IsNullOrWhiteSpace(_rutas.Respaldos) || nombre != Path.GetFileName(nombre)
            || !nombre.EndsWith(".dump", StringComparison.OrdinalIgnoreCase))
        {
            throw new ConflictoOperacionException("La ubicación del respaldo no es válida.");
        }

        string ruta = Path.GetFullPath(Path.Combine(_rutas.Respaldos, nombre));
        if (!string.Equals(ruta, Path.GetFullPath(respaldo.Ruta),
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
        {
            throw new ConflictoOperacionException("El respaldo no pertenece a la carpeta autorizada.");
        }

        return ruta;
    }


    private void AsegurarArchivo(Respaldo respaldo)
    {
        if (!_archivos.Existe(RutaRegistrada(respaldo)))
        {
            throw new ConflictoOperacionException(
                $"El archivo {respaldo.NombreArchivo} no existe en la carpeta de respaldos.");
        }
    }

    private async Task<Respaldo> ObtenerRespaldoAsync(int idRespaldo, CancellationToken cancellationToken)
    {
        return await _unidad.Respaldos.ObtenerPorIdAsync(idRespaldo, cancellationToken).ConfigureAwait(false)
            ?? throw new RecursoNoEncontradoException($"No existe el respaldo {idRespaldo}.");
    }

    private async Task<Dictionary<int, string>> NombresUsuariosAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<Usuario> usuarios = await _unidad.Usuarios.ListarAsync(cancellationToken).ConfigureAwait(false);
        return usuarios.ToDictionary(usuario => usuario.Id, usuario => usuario.Nombres);
    }

    private static RespaldoResultado Mapear(Respaldo respaldo, Dictionary<int, string> usuarios)
        => new(
            respaldo.Id,
            respaldo.Numero,
            respaldo.NombreArchivo,
            respaldo.Ruta,
            respaldo.FechaHora,
            respaldo.TamanoBytes,
            respaldo.IdAdmin,
            respaldo.IdAdmin is { } idAdmin && usuarios.TryGetValue(idAdmin, out string? nombre) ? nombre : null,
            respaldo.Verificado);
}
