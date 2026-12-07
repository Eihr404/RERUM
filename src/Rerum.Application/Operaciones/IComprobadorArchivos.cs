namespace Rerum.Application.Operaciones;

public interface IComprobadorArchivos
{
    bool Existe(string ruta);

    long Tamano(string ruta);

    long? EspacioLibre(string carpeta);

    void AsegurarCarpeta(string carpeta);
}
