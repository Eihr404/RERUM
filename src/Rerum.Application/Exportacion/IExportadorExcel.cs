namespace Rerum.Application.Exportacion;

/// <summary>Genera un libro Excel tabular reutilizable por todos los módulos.</summary>
public interface IExportadorExcel
{
    byte[] ExportarTabla(string nombreHoja, IReadOnlyList<string> encabezados, IReadOnlyList<IReadOnlyList<string>> filas);

    byte[] ExportarTablaConTipos(string nombreHoja, IReadOnlyList<string> encabezados,
        IReadOnlyList<IReadOnlyList<object?>> filas);
}
