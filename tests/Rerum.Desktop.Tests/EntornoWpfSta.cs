using System.Windows;
using System.Windows.Threading;

namespace Rerum.Desktop.Tests;

internal static class EntornoWpfSta
{
    private static readonly Lazy<Task<Dispatcher>> Hilo = new(IniciarAsync);

    public static async Task EjecutarAsync(Action prueba)
    {
        Dispatcher dispatcher = await Hilo.Value.WaitAsync(TimeSpan.FromSeconds(15));
        await dispatcher.InvokeAsync(prueba).Task.WaitAsync(TimeSpan.FromSeconds(30));
    }

    private static Task<Dispatcher> IniciarAsync()
    {
        var iniciado = new TaskCompletionSource<Dispatcher>(TaskCreationOptions.RunContinuationsAsynchronously);
        var hilo = new Thread(() =>
        {
            try
            {
                var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.InitializeComponent();
                iniciado.SetResult(app.Dispatcher);
            }
            catch (Exception error)
            {
                iniciado.SetException(error);
                return;
            }

            Dispatcher.Run();
        })
        { IsBackground = true, Name = "RERUM WPF STA" };

        hilo.SetApartmentState(ApartmentState.STA);
        hilo.Start();
        return iniciado.Task;
    }
}
