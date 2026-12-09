namespace Rerum.Application.Configuration;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public int TokenHoras { get; set; } = 8;

    public int InactividadMinutos { get; set; } = 30;

    /// <summary>Intentos fallidos consecutivos antes de bloquear la cuenta.</summary>
    public int MaxIntentosFallidos { get; set; } = 5;

    /// <summary>Duración del bloqueo temporal tras superar los intentos permitidos.</summary>
    public int MinutosBloqueo { get; set; } = 15;
}

public sealed class BajaFisicaOptions
{
    public const string SectionName = "BajaFisica";

    public int Horas { get; set; } = 48;
}

public sealed class PrestamosOptions
{
    public const string SectionName = "Prestamos";

    public string HoraLimite { get; set; } = "17:30";
}

public sealed class ArchivosOptions
{
    public const string SectionName = "Archivos";

    public string Imagenes { get; set; } = string.Empty;

    public string Documentos { get; set; } = string.Empty;
}

public sealed class RespaldosOptions
{
    public const string SectionName = "Respaldos";

    public string Carpeta { get; set; } = string.Empty;

    public string Prefijo { get; set; } = "respaldo";

    public int RetencionDias { get; set; } = 30;

    public string HoraProgramada { get; set; } = "22:00";

    public string? CarpetaSecundariaProtegida { get; set; }

    // Confirmar sólo en una instancia única con ambas raíces locales bajo control exclusivo.
    public bool RaicesLocalesExclusivas { get; set; }

    public bool HabilitarEnsayoAislado { get; set; }

    public string IdentidadControlRestauracion { get; set; } = string.Empty;

    public string RutaPgDump { get; set; } = "pg_dump";

    public string RutaPgRestore { get; set; } = "pg_restore";
}

public sealed class ImportacionOptions
{
    public const string SectionName = "Importacion";

    public string Hoja { get; set; } = "Inventario Fisico (2)";
}
