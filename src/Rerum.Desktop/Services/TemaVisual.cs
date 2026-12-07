using System.Windows;

namespace Rerum.Desktop.Services;

internal static class TemaVisual
{
    public static bool EsOscuro { get; private set; }

    public static void Aplicar(bool oscuro)
    {
        var diccionarios = Application.Current.Resources.MergedDictionaries;
        int indice = diccionarios
            .Select((diccionario, posicion) => (diccionario, posicion))
            .First(par => par.diccionario.Source?.OriginalString is { } ruta
                && (ruta.EndsWith("Resources/TemaClaro.xaml", StringComparison.Ordinal)
                    || ruta.EndsWith("Resources/TemaOscuro.xaml", StringComparison.Ordinal))).posicion;

        string archivo = oscuro ? "TemaOscuro" : "TemaClaro";
        diccionarios[indice] = new ResourceDictionary
        {
            Source = new Uri($"/Rerum.Desktop;component/Resources/{archivo}.xaml", UriKind.Relative)
        };
        EsOscuro = oscuro;
    }
}
