using System.Windows.Input;

namespace Rerum.Desktop.ViewModels;

internal sealed class ComandoVisual(Action ejecutar, Func<bool>? habilitado = null) : ICommand
{
    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => habilitado?.Invoke() ?? true;

    public void Execute(object? parameter)
    {
        if (CanExecute(parameter))
        {
            ejecutar();
        }
    }

    public void Actualizar() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
