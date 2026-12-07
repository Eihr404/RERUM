using System.Windows.Input;

namespace Rerum.Desktop.Comun;

/// <summary>Comando asíncrono reutilizable que evita ejecuciones simultáneas.</summary>
public sealed class ComandoAsincrono : ICommand
{
    private readonly Func<Task> _ejecutar;
    private readonly Func<bool>? _puedeEjecutar;
    private bool _enEjecucion;

    public ComandoAsincrono(Func<Task> ejecutar, Func<bool>? puedeEjecutar = null)
    {
        ArgumentNullException.ThrowIfNull(ejecutar);

        _ejecutar = ejecutar;
        _puedeEjecutar = puedeEjecutar;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter)
        => !_enEjecucion && (_puedeEjecutar?.Invoke() ?? true);

    public async void Execute(object? parameter)
    {
        await EjecutarAsync().ConfigureAwait(true);
    }

    /// <summary>Permite invocar el comando de forma determinista desde pruebas unitarias.</summary>
    public async Task EjecutarAsync()
    {
        if (!CanExecute(null))
        {
            return;
        }

        try
        {
            _enEjecucion = true;
            NotificarCambioEjecucion();
            await _ejecutar().ConfigureAwait(true);
        }
        finally
        {
            _enEjecucion = false;
            NotificarCambioEjecucion();
        }
    }

    public void NotificarCambioEjecucion()
        => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
