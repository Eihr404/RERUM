using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Rerum.Contracts.Comun;
using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Modules.Autenticacion.ViewModels;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;
using Rerum.Desktop.ViewModels;

namespace Rerum.Desktop.Tests;

public sealed class PresentacionAuditoriaTests
{
    [Fact]
    public void DiaCompletoDeEcuadorIncluyeElUltimoInstanteSinTomarElDiaSiguiente()
    {
        var dia = new DateTime(2026, 12, 7);
        Assert.True(PresentacionAuditoria.IntentarIntervalo(dia, dia, ZonaHorariaCliente.Ecuador, out var inicio, out var fin));
        Assert.Equal(new DateTime(2026, 12, 7, 5, 0, 0, DateTimeKind.Utc), inicio);
        Assert.Equal(new DateTime(2026, 12, 8, 5, 0, 0, DateTimeKind.Utc).AddTicks(-1), fin);
        Assert.False(PresentacionAuditoria.IntentarIntervalo(dia.AddDays(1), dia, ZonaHorariaCliente.Local, out _, out _));
        Assert.True(PresentacionAuditoria.IntentarIntervalo(null, null, ZonaHorariaCliente.Local, out inicio, out fin));
        Assert.Null(inicio);
        Assert.Null(fin);
    }

    [Fact]
    public void DistingueActorCuentaAfectadaYSistemaYConservaElEnmascaramiento()
    {
        var registro = new AuditoriaDto(1, null, "LOGIN_FALLIDO", "ADMINISTRACION", "42",
            new DateTimeOffset(2026, 12, 8, 1, 2, 3, TimeSpan.Zero),
            CuentaAfectada: 42, UsuarioAfectado: "cuenta.prueba", Origen: "sin_autenticacion");
        var fila = PresentacionAuditoria.Fila(registro, ZonaHorariaCliente.Ecuador);
        Assert.Equal("07/12/2026 20:02:03", fila.FechaLocal);
        Assert.Equal("Sin actor autenticado", fila.Actor);
        Assert.Equal("cuenta.prueba (ID 42)", fila.CuentaAfectada);
        Assert.Equal("Sistema", PresentacionAuditoria.Fila(registro with { Origen = "sistema" }, ZonaHorariaCliente.Local).Actor);
        Assert.Equal("admin.prueba (ID 3)", PresentacionAuditoria.Fila(
            registro with { Actor = 3, UsuarioActor = "admin.prueba" }, ZonaHorariaCliente.Local).Actor);

        string detalle = PresentacionAuditoria.Detalle("""{"activo":false,"ultimoAcceso":null,"camposOmitidos":"[OCULTO]"}""");
        Assert.Contains("activo: No", detalle);
        Assert.Contains("ultimoAcceso: Sin valor", detalle);
        Assert.Contains("Información protegida", detalle);
        Assert.DoesNotContain("[OCULTO]", detalle);
        Assert.Equal("Sin datos registrados.", PresentacionAuditoria.Detalle(null));
    }

    [Fact]
    public async Task UnaEtiquetaExistenteAdoptaElTemaSinRecrearse()
    {
        var resultado = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var hilo = new Thread(() =>
        {
            try
            {
                var app = new App();
                app.InitializeComponent();
                var etiqueta = new Label { Content = "Usuario" };
                var ventana = new Window { Content = etiqueta };
                ventana.Measure(new Size(240, 100));
                var claro = Assert.IsType<SolidColorBrush>(etiqueta.Foreground).Color;
                TemaVisual.Aplicar(true);
                var oscuro = Assert.IsType<SolidColorBrush>(etiqueta.Foreground).Color;
                Assert.Equal(Assert.IsType<SolidColorBrush>(app.FindResource("Texto")).Color, oscuro);
                Assert.NotEqual(claro, oscuro);
                TemaVisual.Aplicar(false);
                Assert.Equal(claro, Assert.IsType<SolidColorBrush>(etiqueta.Foreground).Color);
                ventana.Close();
                VerificarNavegacion();
                resultado.SetResult();
            }
            catch (Exception ex)
            {
                resultado.SetException(ex);
            }
        })
        { IsBackground = true };
        hilo.SetApartmentState(ApartmentState.STA);
        hilo.Start();
        await resultado.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    private static void VerificarNavegacion()
    {
        using var cliente = new ClienteApi();
        var conexion = new ConexionViewModel(
            new AlmacenConfiguracionServidor("conexion-pruebas.json"), new ComprobadorConexion(cliente));
        var almacen = new AlmacenSesionEnMemoria();
        var destino = new Uri("https://localhost:7246");
        almacen.Establecer("token-sintetico", new UsuarioDto { Activo = true, Rol = "r_admin" }, destino);
        var gestor = new GestorSesionCliente(new ClienteAutenticacionApi(cliente), almacen);
        using var sesion = new MainWindowViewModel(almacen, gestor);
        using var auditoria = new AuditoriaViewModel(cliente, almacen, gestor);
        var ventana = new MainWindow(conexion, sesion, auditoria);
        ventana.Measure(new Size(1000, 700));
        var shell = Assert.IsType<ShellViewModel>(ventana.DataContext);
        var modulo = Assert.IsType<ContentControl>(ventana.FindName("ModuloAuditoria"));
        var rutaAuditoria = Assert.Single(shell.Rutas, r => r.Titulo == "Historial y auditoría");
        foreach (string ruta in new[] { "Inicio", "Compras", "Reportes", "Productos", "Configuración" })
        {
            shell.Ruta = Assert.Single(shell.Rutas, r => r.Titulo == ruta);
            Assert.Equal(Visibility.Collapsed, modulo.Visibility);
            Assert.Null(modulo.Content);
        }

        shell.Ruta = rutaAuditoria;
        Assert.True(shell.EnAuditoria);
        Assert.Same(auditoria, modulo.Content);
        Assert.Equal(Visibility.Visible, modulo.Visibility);
        almacen.ActualizarUsuario(new UsuarioDto { Rol = "r_asistente", Activo = true });
        shell.Ruta = shell.Rutas[0];
        shell.Ruta = rutaAuditoria;
        Assert.DoesNotContain(rutaAuditoria, shell.Rutas);
        Assert.Equal(Visibility.Collapsed, modulo.Visibility);
        Assert.Null(modulo.Content);
        ventana.Close();
    }
}
