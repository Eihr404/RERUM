using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Rerum.Contracts.Catalogos;
using Rerum.Contracts.Comun;
using Rerum.Contracts.Productos;
using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Modules.Autenticacion.ViewModels;
using Rerum.Desktop.Modules.Autenticacion.Views;
using Rerum.Desktop.Modules.Catalogos;
using Rerum.Desktop.Modules.Catalogos.Views;
using Rerum.Desktop.Modules.Productos;
using Rerum.Desktop.Modules.Trabajadores.Views;
using Rerum.Desktop.Modules.Usuarios.Views;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;
using Rerum.Desktop.ViewModels;
using Rerum.Desktop.Views;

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
    public Task UnaEtiquetaExistenteAdoptaElTemaSinRecrearse()
        => EntornoWpfSta.EjecutarAsync(() =>
        {
            TemaVisual.Aplicar(false);
            var etiqueta = new Label { Content = "Usuario" };
            var ventana = new Window { Content = etiqueta };
            ventana.Measure(new Size(240, 100));
            var claro = Assert.IsType<SolidColorBrush>(etiqueta.Foreground).Color;
            TemaVisual.Aplicar(true);
            var oscuro = Assert.IsType<SolidColorBrush>(etiqueta.Foreground).Color;
            Assert.Equal(ColorTema("Texto"), oscuro);
            Assert.NotEqual(claro, oscuro);
            TemaVisual.Aplicar(false);
            Assert.Equal(claro, Assert.IsType<SolidColorBrush>(etiqueta.Foreground).Color);
            ventana.Close();
            VerificarNavegacion();
        });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task LosFormulariosAbrenYCierranConLosRecursosDelTema(bool oscuro)
        => EntornoWpfSta.EjecutarAsync(() =>
        {
            TemaVisual.Aplicar(oscuro);
            using var cliente = new ClienteApi();
            var conexion = new ConexionViewModel(
                new AlmacenConfiguracionServidor("conexion-pruebas.json"), new ComprobadorConexion(cliente));
            var almacen = new AlmacenSesionEnMemoria();
            var acceso = new LoginViewModel(new ClienteAutenticacionApi(cliente), almacen, new PreferenciasPrueba());
            var contexto = new ContextoModulo(new ClienteModuloApi(cliente), almacen);
            AreaTrabajoDto[] areas = [new() { Id = 1, Nombre = "Área de prueba" }];
            var propietario = new Window { ShowActivated = false, ShowInTaskbar = false, Width = 320, Height = 200 };
            propietario.Show();
            try
            {
                var catalogo = new EditarCatalogoWindow(propietario, CatalogoInventario.Categorias, null,
                    (_, _) => throw new InvalidOperationException("Cancelar no debe guardar."));
                AbrirYCancelar(catalogo);
                var trabajador = new TrabajadorDialog(areas) { Owner = propietario };
                AbrirYCancelar(trabajador);
                Assert.Null(trabajador.Solicitud);

                var producto = new DetalleProductoDto(new ProductoDto
                {
                    CodigoBarras = "AREA-01",
                    Nombre = "Activo",
                    Estado = "DISPONIBLE",
                    Tipo = "Activo",
                    EsActivo = true
                }, [], [], [], []);
                Assert.NotNull(PresentacionCodigoBarras.Crear(producto.Producto.CodigoBarras));
                Assert.NotNull(PresentacionCodigoBarras.Crear(producto.Producto.CodigoBarras, historico: true));
                Assert.Null(PresentacionCodigoBarras.Crear("*INVALIDO*"));
                Window[] dialogos =
                [
                    new EditarCatalogoWindow(propietario, CatalogoInventario.Tallas, new FilaCatalogo(1, "M", ""),
                        (_, _) => throw new InvalidOperationException("Cancelar no debe guardar.")),
                    new ProductoWindow(propietario, producto, [], _ => throw new InvalidOperationException("Cancelar no debe guardar."),
                        _ => throw new InvalidOperationException("Sin imagen no se consulta."), CancellationToken.None),
                    new Window { Owner = propietario, Content = new ProductosView(), Width = 800, Height = 600 },
                    new AreasTrabajoDialog(contexto, areas, CancellationToken.None) { Owner = propietario },
                    new UsuarioDialog { Owner = propietario },
                    new UsuarioDialog(new UsuarioDto { Rol = "r_asistente", Activo = true }) { Owner = propietario },
                    new PasswordTemporalDialog { Owner = propietario },
                    new ConfirmacionWindow(propietario, "Confirmación de prueba", "Cancelar"),
                    new LoginView(acceso, _ => throw new InvalidOperationException("Cancelar no debe configurar.")) { Owner = propietario },
                    new AccesoPendienteWindow(conexion) { Owner = propietario },
                    new Window { Owner = propietario, Content = new AuditoriaView(), Width = 800, Height = 600 }
                ];
                foreach (Window dialogo in dialogos)
                {
                    AbrirYCancelar(dialogo);
                }

                bool configuracionVisible = false;
                var cerrarConfiguracion = propietario.Dispatcher.InvokeAsync(() =>
                {
                    if (propietario.OwnedWindows.OfType<ConfiguracionConexionWindow>().SingleOrDefault() is { } ventana)
                    {
                        configuracionVisible = ventana.IsVisible;
                        ventana.Close();
                    }
                }, DispatcherPriority.ApplicationIdle);
                ConfiguracionConexionWindow.Abrir(propietario, conexion);
                cerrarConfiguracion.Task.GetAwaiter().GetResult();
                Assert.True(configuracionVisible);
            }
            finally
            {
                propietario.Close();
                TemaVisual.Aplicar(false);
            }
        });

    private static void AbrirYCancelar(Window ventana)
    {
        ventana.ShowActivated = false;
        ventana.ShowInTaskbar = false;
        bool visible = false;
        Label[] etiquetas = [];
        Color? fondo = null;
        var cerrar = ventana.Dispatcher.InvokeAsync(() =>
        {
            try
            {
                visible = ventana.IsLoaded && ventana.IsVisible;
                if (ventana is EditarCatalogoWindow or TrabajadorDialog)
                {
                    etiquetas = ElementosVisuales(ventana).OfType<Label>().Where(item => item.IsVisible).ToArray();
                    fondo = (ventana.Background as SolidColorBrush)?.Color;
                }
            }
            finally
            {
                ventana.Close();
            }
        }, DispatcherPriority.ApplicationIdle);

        Assert.False(ventana.ShowDialog());
        cerrar.Task.GetAwaiter().GetResult();
        Assert.True(visible, ventana.GetType().Name);
        if (ventana is EditarCatalogoWindow or TrabajadorDialog)
        {
            Assert.NotEmpty(etiquetas);
            Assert.Equal(ColorTema("Fondo"), fondo);
            Assert.All(etiquetas, etiqueta =>
            {
                Assert.NotNull(etiqueta.Target);
                Assert.Equal(ColorTema("Texto"), Assert.IsType<SolidColorBrush>(etiqueta.Foreground).Color);
            });
        }
    }

    private static IEnumerable<DependencyObject> ElementosVisuales(DependencyObject raiz)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(raiz); i++)
        {
            DependencyObject hijo = VisualTreeHelper.GetChild(raiz, i);
            yield return hijo;
            foreach (DependencyObject descendiente in ElementosVisuales(hijo))
            {
                yield return descendiente;
            }
        }
    }

    private static Color ColorTema(string clave)
        => Assert.IsType<SolidColorBrush>(Application.Current.FindResource(clave)).Color;

    private sealed class PreferenciasPrueba : IPreferenciasUsuarioLocal
    {
        public PreferenciasLocalesDto Cargar() => new();
        public void Guardar(PreferenciasLocalesDto preferencias) =>
            throw new InvalidOperationException("La prueba no escribe preferencias.");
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
