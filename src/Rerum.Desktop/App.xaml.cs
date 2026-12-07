using System.Windows;

namespace Rerum.Desktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
#if DEBUG
        if (Array.Exists(e.Args, static argumento => argumento == "--previsualizar-ui"))
        {
            MainWindow = new MainWindow { Title = "RERUM · Previsualización de desarrollo" };
            MainWindow.Show();
            return;
        }
#endif
        MainWindow = new Views.AccesoPendienteWindow();
        MainWindow.Show();
    }
}
