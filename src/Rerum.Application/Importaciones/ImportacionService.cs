using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Rerum.Application.Abstractions;
using Rerum.Application.Configuration;
using Rerum.Application.Operaciones;
using Rerum.Domain.Comun;
using Rerum.Domain.Entidades;
using Rerum.Domain.Enums;

namespace Rerum.Application.Importaciones;

public sealed partial class ImportacionService : IImportacionService
{
    public const int FilaInicial = 4;
    private const int MaximoFilas = 5000;
    private const string ClaveBloqueo = "IMPORTACION";

    private readonly IUnidadDeTrabajo _unidad;
    private readonly IContextoUsuario _identidad;
    private readonly TimeProvider _reloj;
    private readonly ILectorInventarioExcel _lector;
    private readonly ImportacionOptions _opciones;

    public ImportacionService(
        IUnidadDeTrabajo unidad,
        IContextoUsuario identidad,
        TimeProvider reloj,
        ILectorInventarioExcel lector,
        ImportacionOptions opciones)
    {
        ArgumentNullException.ThrowIfNull(unidad);
        ArgumentNullException.ThrowIfNull(identidad);
        ArgumentNullException.ThrowIfNull(reloj);
        ArgumentNullException.ThrowIfNull(lector);
        ArgumentNullException.ThrowIfNull(opciones);

        _unidad = unidad;
        _identidad = identidad;
        _reloj = reloj;
        _lector = lector;
        _opciones = opciones;
    }

    public async Task<ResultadoImportacion> PrevisualizarAsync(
        Stream archivo,
        string nombreArchivo,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(archivo);
        Usuario usuario = AccesoOperaciones.Administrador(_identidad);
        string nombre = NormalizarNombreArchivo(nombreArchivo);
        IReadOnlyList<FilaInventarioExcel> filas = LeerFilas(archivo);

        Analisis analisis = await AnalizarAsync(filas, cancellationToken).ConfigureAwait(false);
        return Resultado(0, nombre, _reloj.GetUtcNow(), usuario, analisis);
    }

    public async Task<ResultadoImportacion> ConfirmarAsync(
        Stream archivo,
        string nombreArchivo,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(archivo);
        Usuario usuario = AccesoOperaciones.Administrador(_identidad);
        string nombre = NormalizarNombreArchivo(nombreArchivo);
        IReadOnlyList<FilaInventarioExcel> filas = LeerFilas(archivo);
        DateTimeOffset ahora = _reloj.GetUtcNow();
        Importacion? registro = null;
        Analisis? analisis = null;

        await _unidad.IniciarTransaccionAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _unidad.BloquearOperacionAsync(ClaveBloqueo, 1, cancellationToken).ConfigureAwait(false);
            await EfectosInventario.BloquearActivosAsync(_unidad, cancellationToken).ConfigureAwait(false);
            await _unidad.BloquearOperacionAsync(Rerum.Application.Catalogos.CatalogosInventarioService.ClaveBloqueo, 1, cancellationToken).ConfigureAwait(false);
            analisis = await AnalizarAsync(filas, cancellationToken).ConfigureAwait(false);

            Dictionary<string, CategoriaArea> categorias = new(StringComparer.Ordinal);
            foreach (CategoriaArea existente in analisis.Categorias)
            {
                categorias.TryAdd(ClaveCategoria(existente.NombreArea, existente.CodigoPrefijo), existente);
            }

            foreach (FilaValida fila in analisis.Validas)
            {
                string clave = ClaveCategoria(fila.Area, fila.Prefijo);
                if (!categorias.TryGetValue(clave, out CategoriaArea? categoria))
                {
                    categoria = new CategoriaArea { NombreArea = fila.Area, CodigoPrefijo = fila.Prefijo };
                    categoria.Validar();
                    await _unidad.CategoriasArea.AgregarAsync(categoria, cancellationToken).ConfigureAwait(false);
                    categorias.Add(clave, categoria);
                }

                Producto producto = new()
                {
                    CodigoBarras = fila.Codigo,
                    IdCategoria = categoria.Id,
                    Categoria = categoria,
                    Nombre = fila.Descripcion,
                    Tipo = TipoProducto.Activo,
                    CantidadActual = 1,
                    StockMinimo = 0,
                    EstadoOperativo = EstadoOperativoProducto.Bueno,
                    Estado = EstadoProducto.Disponible,
                    FechaRegistro = ahora
                };
                await _unidad.Productos.AgregarAsync(producto, cancellationToken).ConfigureAwait(false);
            }

            registro = new Importacion
            {
                NombreArchivo = nombre,
                FechaHora = ahora,
                IdAdmin = usuario.Id,
                FilasTotales = analisis.FilasTotales,
                FilasOk = analisis.Validas.Count,
                FilasError = analisis.FilasConError,
                DetalleErrores = analisis.Errores.Count == 0 ? null : JsonSerializer.Serialize(analisis.Errores),
                Estado = analisis.FilasConError == 0 ? EstadoImportacion.Completada : EstadoImportacion.ConErrores
            };
            registro.Validar();
            await _unidad.Importaciones.AgregarAsync(registro, cancellationToken).ConfigureAwait(false);

            await _unidad.GuardarCambiosAsync(cancellationToken).ConfigureAwait(false);
            await _unidad.ConfirmarTransaccionAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await _unidad.RevertirTransaccionAsync(cancellationToken).ConfigureAwait(false);
            throw;
        }

        return Resultado(registro!.Id, nombre, ahora, usuario, analisis!);
    }

    public async Task<IReadOnlyList<ResultadoImportacion>> HistorialAsync(CancellationToken cancellationToken = default)
    {
        AccesoOperaciones.Administrador(_identidad);

        IReadOnlyList<Importacion> importaciones = await _unidad.Importaciones
            .ListarAsync(cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<Usuario> usuarios = await _unidad.Usuarios.ListarAsync(cancellationToken).ConfigureAwait(false);
        Dictionary<int, string> nombres = usuarios.ToDictionary(usuario => usuario.Id, usuario => usuario.Nombres);

        return importaciones
            .OrderByDescending(importacion => importacion.FechaHora)
            .Select(importacion => new ResultadoImportacion(
                importacion.Id,
                importacion.NombreArchivo,
                importacion.FechaHora,
                importacion.IdAdmin,
                importacion.IdAdmin is { } idAdmin && nombres.TryGetValue(idAdmin, out string? admin) ? admin : null,
                importacion.FilasTotales,
                importacion.FilasOk,
                importacion.FilasError,
                importacion.Estado.ACodigo(),
                LeerErrores(importacion.DetalleErrores),
                []))
            .ToArray();
    }

    private IReadOnlyList<FilaInventarioExcel> LeerFilas(Stream archivo)
    {
        IReadOnlyList<FilaInventarioExcel> filas = _lector.Leer(archivo, _opciones.Hoja, FilaInicial);
        if (filas.Count == 0)
        {
            throw new ArgumentException(
                $"La hoja '{_opciones.Hoja}' no contiene filas de datos desde la fila {FilaInicial}.",
                nameof(archivo));
        }

        if (filas.Count > MaximoFilas)
        {
            throw new ArgumentException($"El archivo supera el máximo de {MaximoFilas} filas.", nameof(archivo));
        }

        return filas;
    }

    private async Task<Analisis> AnalizarAsync(
        IReadOnlyList<FilaInventarioExcel> filas,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<Producto> productos = await _unidad.Productos.ListarAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<CategoriaArea> categorias = await _unidad.CategoriasArea.ListarAsync(cancellationToken)
            .ConfigureAwait(false);

        HashSet<string> existentes = productos
            .Select(producto => producto.CodigoBarras.ToUpperInvariant())
            .ToHashSet(StringComparer.Ordinal);
        var alternos = (await _unidad.Productos.ListarCodigosAlternosAsync(cancellationToken).ConfigureAwait(false))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var historicos = (await _unidad.Bajas.ListarAsync(cancellationToken).ConfigureAwait(false))
            .Select(baja => baja.CodigoBarrasSnapshot).ToHashSet(StringComparer.OrdinalIgnoreCase);
        HashSet<string> clavesCategorias = categorias
            .Select(categoria => ClaveCategoria(categoria.NombreArea, categoria.CodigoPrefijo))
            .ToHashSet(StringComparer.Ordinal);
        HashSet<string> vistos = new(StringComparer.Ordinal);
        HashSet<string> nuevasCategorias = new(StringComparer.Ordinal);
        List<FilaValida> validas = [];
        List<ErrorImportacionResultado> errores = [];
        List<string> advertencias = [];
        int filasConError = 0;

        foreach (FilaInventarioExcel fila in filas)
        {
            List<ErrorImportacionResultado> erroresFila = [];
            string? descripcion = Validar(fila, fila.Descripcion, "C", "descripción", 300, erroresFila);
            string? area = Validar(fila, fila.Area, "D", "área", 100, erroresFila);
            string? prefijo = Validar(fila, fila.Prefijo, "E", "prefijo", 10, erroresFila)?.ToUpperInvariant();
            string? codigo = Validar(fila, fila.Codigo, "F", "código", 50, erroresFila)?.ToUpperInvariant();

            if (codigo is not null)
            {
                string? errorCodigo = ValidarCodigo(codigo, prefijo);
                if (errorCodigo is not null)
                {
                    erroresFila.Add(new ErrorImportacionResultado(fila.Fila, "F", errorCodigo, fila.Codigo));
                }
                else if (!vistos.Add(codigo))
                {
                    erroresFila.Add(new ErrorImportacionResultado(
                        fila.Fila, "F", "El código está repetido en el archivo.", codigo));
                }
                else if (existentes.Contains(codigo))
                {
                    erroresFila.Add(new ErrorImportacionResultado(
                        fila.Fila, "F", "El código ya existe en el inventario; la fila se omite.", codigo));
                }
                else if (alternos.Contains(codigo) || historicos.Contains(codigo))
                {
                    erroresFila.Add(new ErrorImportacionResultado(
                        fila.Fila, "F", "El código coincide con un código comercial o histórico de baja.", codigo));
                }
            }

            if (erroresFila.Count > 0)
            {
                filasConError++;
                errores.AddRange(erroresFila);
                continue;
            }

            validas.Add(new FilaValida(fila.Fila, codigo!, descripcion!, area!, prefijo!));

            string clave = ClaveCategoria(area!, prefijo!);
            if (!clavesCategorias.Contains(clave) && nuevasCategorias.Add(clave))
            {
                advertencias.Add($"Se creará el área '{area}' con prefijo {prefijo}.");
            }

            if (decimal.TryParse(fila.Cantidad, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal cantidad)
                && cantidad > 1)
            {
                advertencias.Add(
                    $"Fila {fila.Fila}: la cantidad {cantidad.ToString(CultureInfo.InvariantCulture)} se normaliza a 1 "
                    + "porque cada fila es una unidad física con código propio.");
            }
        }

        return new Analisis(filas.Count, validas, errores, filasConError, advertencias, categorias);
    }

    private static string? Validar(
        FilaInventarioExcel fila,
        string? valor,
        string columna,
        string campo,
        int maximo,
        List<ErrorImportacionResultado> errores)
    {
        string? limpio = valor?.Trim();
        if (string.IsNullOrEmpty(limpio))
        {
            errores.Add(new ErrorImportacionResultado(fila.Fila, columna, $"El campo {campo} es obligatorio.", valor));
            return null;
        }

        if (limpio.Length > maximo)
        {
            errores.Add(new ErrorImportacionResultado(
                fila.Fila, columna, $"El campo {campo} admite hasta {maximo} caracteres.", limpio));
            return null;
        }

        return limpio;
    }

    private static string? ValidarCodigo(string codigo, string? prefijo)
    {
        if (!PatronCodigo().IsMatch(codigo))
        {
            return "El código solo admite letras, números y guiones, con el formato PREFIJO-NNNN.";
        }

        if (prefijo is null)
        {
            return null;
        }

        string inicio = prefijo + "-";
        if (!codigo.StartsWith(inicio, StringComparison.Ordinal))
        {
            return $"El código no empieza con el prefijo {prefijo} de la columna E.";
        }

        string sufijo = codigo[inicio.Length..];
        return sufijo.Length > 0 && sufijo.All(char.IsAsciiDigit)
            ? null
            : "Después del prefijo, el código debe terminar en un número, por ejemplo PREFIJO-0001.";
    }

    private static ResultadoImportacion Resultado(
        int id,
        string nombre,
        DateTimeOffset fecha,
        Usuario usuario,
        Analisis analisis)
        => new(
            id,
            nombre,
            fecha,
            usuario.Id,
            usuario.Nombres,
            analisis.FilasTotales,
            analisis.Validas.Count,
            analisis.FilasConError,
            (analisis.FilasConError == 0 ? EstadoImportacion.Completada : EstadoImportacion.ConErrores).ACodigo(),
            analisis.Errores,
            analisis.Advertencias)
        {
            FilasValidas = analisis.Validas.Select(fila => new FilaImportable(fila.Fila, fila.Codigo, fila.Descripcion, fila.Area))
                .ToArray()
        };

    private static List<ErrorImportacionResultado> LeerErrores(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<ErrorImportacionResultado>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static string NormalizarNombreArchivo(string? nombreArchivo)
    {
        string nombre = Path.GetFileName(nombreArchivo?.Trim() ?? string.Empty);
        if (string.IsNullOrWhiteSpace(nombre))
        {
            throw new ArgumentException("El nombre del archivo es obligatorio.", nameof(nombreArchivo));
        }

        if (!nombre.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Solo se admiten archivos .xlsx.", nameof(nombreArchivo));
        }

        return nombre.Length > 255 ? nombre[^255..] : nombre;
    }

    private static string ClaveCategoria(string nombreArea, string codigoPrefijo)
        => $"{nombreArea.Trim().ToUpperInvariant()}|{codigoPrefijo.Trim().ToUpperInvariant()}";

    [GeneratedRegex(@"^[A-Z0-9]+(-[A-Z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex PatronCodigo();

    private sealed record FilaValida(int Fila, string Codigo, string Descripcion, string Area, string Prefijo);

    private sealed record Analisis(
        int FilasTotales,
        IReadOnlyList<FilaValida> Validas,
        IReadOnlyList<ErrorImportacionResultado> Errores,
        int FilasConError,
        IReadOnlyList<string> Advertencias,
        IReadOnlyList<CategoriaArea> Categorias);
}
