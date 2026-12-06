using Rerum.Domain.Comun;
using Rerum.Domain.Enums;
using Rerum.Domain.ValueObjects;

namespace Rerum.Domain.Entidades;

/// <summary>
/// Documento asociado a un movimiento o a un préstamo. Solo se guarda la ruta
/// relativa; el archivo vive en la carpeta compartida.
/// </summary>
public sealed class Documento
{
    public int Id { get; set; }

    public int? IdMovimiento { get; set; }

    public Movimiento? Movimiento { get; set; }

    public int? IdPrestamo { get; set; }

    public Prestamo? Prestamo { get; set; }

    public string NombreArchivo { get; set; } = string.Empty;

    public RutaDocumento Ruta { get; set; } = RutaDocumento.Crear("documento.pdf");

    public EstadoArchivo Estado { get; set; } = EstadoArchivo.Disponible;

    public DateTimeOffset? FechaVerificacion { get; set; }

    public string? Descripcion { get; set; }

    public DateTimeOffset FechaRegistro { get; set; } = DateTimeOffset.UtcNow;

    public int IdAdmin { get; set; }

    public Usuario? Admin { get; set; }

    public void Validar()
    {
        if (string.IsNullOrWhiteSpace(NombreArchivo))
        {
            throw new ReglaNegocioException("El nombre del archivo es obligatorio.");
        }

        if ((IdMovimiento is null) == (IdPrestamo is null))
        {
            throw new ReglaNegocioException("El documento debe pertenecer a un movimiento o a un préstamo, no a ambos.");
        }
    }

    public void MarcarVerificacion(bool existe, DateTimeOffset fecha)
    {
        Estado = existe ? EstadoArchivo.Disponible : EstadoArchivo.NoEncontrado;
        FechaVerificacion = fecha;
    }

    public void ReasignarRuta(RutaDocumento ruta, string nombreArchivo, DateTimeOffset fecha)
    {
        ArgumentNullException.ThrowIfNull(ruta);
        ArgumentException.ThrowIfNullOrWhiteSpace(nombreArchivo);

        Ruta = ruta;
        NombreArchivo = nombreArchivo.Trim();
        MarcarVerificacion(existe: true, fecha);
    }
}

/// <summary>Respaldo de la base de datos.</summary>
public sealed class Respaldo
{
    public int Id { get; set; }

    public int Numero { get; set; }

    public string NombreArchivo { get; set; } = string.Empty;

    public string Ruta { get; set; } = string.Empty;

    public DateTimeOffset FechaHora { get; set; } = DateTimeOffset.UtcNow;

    public long TamanoBytes { get; set; }

    public int? IdAdmin { get; set; }

    public Usuario? Admin { get; set; }

    public bool Verificado { get; set; }

    public void Validar()
    {
        if (Numero <= 0)
        {
            throw new ReglaNegocioException("El número del respaldo debe ser mayor que cero.");
        }

        NombreRespaldo.Desde(NombreArchivo);

        if (string.IsNullOrWhiteSpace(Ruta))
        {
            throw new ReglaNegocioException("La ruta del respaldo es obligatoria.");
        }

        if (TamanoBytes < 0)
        {
            throw new ReglaNegocioException("El tamaño del respaldo no puede ser negativo.");
        }
    }

    public void MarcarVerificado(bool verificado)
    {
        Verificado = verificado;
    }
}

/// <summary>Resultado de una importación de Excel.</summary>
public sealed class Importacion
{
    public int Id { get; set; }

    public string NombreArchivo { get; set; } = string.Empty;

    public DateTimeOffset FechaHora { get; set; } = DateTimeOffset.UtcNow;

    public int? IdAdmin { get; set; }

    public Usuario? Admin { get; set; }

    public int FilasTotales { get; set; }

    public int FilasOk { get; set; }

    public int FilasError { get; set; }

    public string? DetalleErrores { get; set; }

    public EstadoImportacion Estado { get; set; } = EstadoImportacion.Completada;

    public void Validar()
    {
        if (string.IsNullOrWhiteSpace(NombreArchivo))
        {
            throw new ReglaNegocioException("El nombre del archivo importado es obligatorio.");
        }

        if (FilasTotales < 0 || FilasOk < 0 || FilasError < 0)
        {
            throw new ReglaNegocioException("Los conteos de la importación no pueden ser negativos.");
        }

        if (FilasTotales != FilasOk + FilasError)
        {
            throw new ReglaNegocioException("El total de filas debe coincidir con las filas correctas y con error.");
        }
    }
}
