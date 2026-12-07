using System.Windows;

namespace Rerum.Desktop.Services;

internal static class TemaVisual
{
    public static void Aplicar(bool oscuro)
    {
        var diccionarios = Application.Current.Resources.MergedDictionaries;
        int indice = diccionarios
            .Select((diccionario, posicion) => (diccionario, posicion))
            .First(par => par.diccionario.Source?.OriginalString.StartsWith(
                "Resources/Tema", StringComparison.Ordinal) == true).posicion;

        string archivo = oscuro ? "TemaOscuro" : "TemaClaro";
        diccionarios[indice] = new ResourceDictionary
        {
            Source = new Uri($"Resources/{archivo}.xaml", UriKind.Relative)
        };
    }
}
