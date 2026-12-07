using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Rerum.Desktop.Comun;

/// <summary>Base común para los ViewModels con notificación de cambios.</summary>
public abstract class BaseViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool EstablecerPropiedad<T>(
        ref T campo,
        T valor,
        [CallerMemberName] string? propiedad = null)
    {
        if (EqualityComparer<T>.Default.Equals(campo, valor))
        {
            return false;
        }

        campo = valor;
        NotificarCambio(propiedad);
        return true;
    }

    protected void NotificarCambio([CallerMemberName] string? propiedad = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propiedad));
}
