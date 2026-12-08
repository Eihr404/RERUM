using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Modules.Trabajadores.Views;
using Rerum.Desktop.Modules.Usuarios.Views;
using Rerum.Desktop.Services;
using Rerum.Desktop.Views;

namespace Rerum.Desktop.Tests;

public sealed class ModulosOperativosF2Tests
{
    [Theory]
    [InlineData("LOGICA", "Deshabilitar")]
    [InlineData("FISICA", "Eliminar definitivamente")]
    public void ElHistorialPresentaLaAccionSinCambiarElCodigoPersistido(string codigo, string etiqueta)
        => Assert.Equal(etiqueta, BajasView.Etiqueta(codigo));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task LasVistasOperativasCarganRecursosEnAmbosTemas(bool oscuro)
        => EntornoWpfSta.EjecutarAsync(() =>
        {
            TemaVisual.Aplicar(oscuro);
            try
            {
                UserControl[] vistas =
                    [new UsuariosView(), new TrabajadoresView(), new BajasView(), new ImportacionView(), new AprobacionesView()];
                foreach (var vista in vistas)
                {
                    var ventana = new Window
                    {
                        Content = vista,
                        Width = 960,
                        Height = 700,
                        ShowActivated = false,
                        ShowInTaskbar = false
                    };
                    try
                    {
                        ventana.Show();
                        ventana.UpdateLayout();
                        ventana.Dispatcher.Invoke(static () => { }, DispatcherPriority.Background);
                        Assert.True(vista.IsLoaded, vista.GetType().Name);
                    }
                    finally
                    {
                        ventana.Close();
                    }
                }

                var dialogo = new TransferirPresidenciaDialog(
                    new UsuarioDto { Id = 1, Nombres = "Presidenta de prueba", Usuario = "presidencia", Rol = "r_admin", Activo = true, EsPresidente = true },
                    [new UsuarioDto { Id = 2, Nombres = "Administrador de prueba", Usuario = "admin.prueba", Rol = "r_admin", Activo = true }])
                {
                    Width = 600,
                    Height = 480,
                    ShowActivated = false,
                    ShowInTaskbar = false
                };
                try
                {
                    dialogo.Show();
                    dialogo.UpdateLayout();
                    dialogo.Dispatcher.Invoke(static () => { }, DispatcherPriority.Background);
                    Assert.True(dialogo.IsLoaded);
                }
                finally
                {
                    dialogo.Close();
                }
            }
            finally
            {
                TemaVisual.Aplicar(false);
            }
        });
}
