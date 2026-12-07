namespace Rerum.Application.Importaciones;

public interface ILectorInventarioExcel
{
    IReadOnlyList<FilaInventarioExcel> Leer(Stream archivo, string hoja, int filaInicial);
}
