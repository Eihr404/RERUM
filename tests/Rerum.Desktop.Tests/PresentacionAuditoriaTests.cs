using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Rerum.Contracts.Catalogos;
using Rerum.Contracts.Compras;
using Rerum.Contracts.Comun;
using Rerum.Contracts.Productos;
using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Modules.Adquisiciones;
using Rerum.Desktop.Modules.Autenticacion.ViewModels;
using Rerum.Desktop.Modules.Autenticacion.Views;
using Rerum.Desktop.Modules.Catalogos;
using Rerum.Desktop.Modules.Catalogos.Views;
using Rerum.Desktop.Modules.Movimientos;
using Rerum.Desktop.Modules.Prestamos.Views;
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
    public async Task AltaDeUsuarioConErrorRecuperableConservaDatosOrdinariosYLimpiaLaPassword()
    {
        await EntornoWpfSta.EjecutarAsync(() =>
        {
            string? usuarioEnviado = null;
            string? nombreEnviado = null;
            string? passwordEnviado = null;
            var dialogo = new UsuarioDialog
            {
                CrearEnServidorAsync = solicitud =>
                {
                    usuarioEnviado = solicitud.Usuario;
                    nombreEnviado = solicitud.Nombres;
                    passwordEnviado = solicitud.PasswordTemporal;
                    return Task.FromResult<string?>("Ya existe un usuario con esos datos.");
                }
            };

            ((TextBox)dialogo.FindName("Cedula")!).Text = "0102030405";
            ((TextBox)dialogo.FindName("Nombres")!).Text = "Cuenta sintética";
            ((TextBox)dialogo.FindName("Username")!).Text = "cuenta.sintetica";
            ((PasswordBox)dialogo.FindName("Password")!).Password = "ClaveTemporal2026!";
            var guardar = (Button)dialogo.FindName("Guardar")!;
            guardar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            Assert.Equal("cuenta.sintetica", usuarioEnviado);
            Assert.Equal("Cuenta sintética", nombreEnviado);
            Assert.Equal("ClaveTemporal2026!", passwordEnviado);
            Assert.Equal(string.Empty, ((PasswordBox)dialogo.FindName("Password")!).Password);
            Assert.Equal("Cuenta sintética", ((TextBox)dialogo.FindName("Nombres")!).Text);
            Assert.Equal("Ya existe un usuario con esos datos.", ((TextBlock)dialogo.FindName("Error")!).Text);
            Assert.Null(dialogo.Creacion);
        });
    }

    [Fact]
    public Task CambioDeRolConConfirmacionIncorrectaConservaDialogoYLimpiaSoloPassword()
        => EntornoWpfSta.EjecutarAsync(() =>
        {
            UsuarioDto usuario = new()
            {
                Id = 7,
                Cedula = "0102030405",
                Nombres = "Administrador de prueba",
                Usuario = "admin.prueba",
                Rol = "r_admin"
            };
            CambiarRolUsuarioDialog dialogo = new(usuario);
            CambiarRolUsuarioRequest? enviada = null;
            dialogo.ConfirmarCambioAsync = solicitud =>
            {
                enviada = solicitud;
                return Task.FromResult<string?>("La contraseña de confirmación no es correcta.");
            };

            var rol = (ComboBox)dialogo.FindName("RolNuevo")!;
            rol.SelectedIndex = 0;
            var soloLectura = (CheckBox)dialogo.FindName("SoloLectura")!;
            soloLectura.IsChecked = true;
            var password = (PasswordBox)dialogo.FindName("Password")!;
            password.Password = "incorrecta";
            dialogo.Show();
            try
            {
                ((Button)dialogo.FindName("Confirmar")!).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                Assert.True(dialogo.IsVisible);
                Assert.Null(dialogo.Solicitud);
                Assert.Equal("r_asistente", enviada?.Rol);
                Assert.True(enviada?.SoloLectura);
                Assert.Equal(string.Empty, password.Password);
                Assert.Equal(0, rol.SelectedIndex);
                Assert.True(soloLectura.IsChecked);
                Assert.Equal("r_admin", usuario.Rol);
                Assert.Equal("La contraseña de confirmación no es correcta.",
                    ((TextBlock)dialogo.FindName("Error")!).Text);
            }
            finally
            {
                dialogo.Close();
            }
        });

    private static readonly string[] AccionesPrestamos = ["Aprobar", "Rechazar", "Devolver", "Documentos"];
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
                var prestamos = new PrestamosView();
                foreach (string accion in AccionesPrestamos)
                {
                    Assert.False(Assert.IsType<Button>(prestamos.FindName(accion)).IsEnabled);
                }

                AbrirYCancelar(new Window { Owner = propietario, Content = prestamos, Width = 800, Height = 600 });
                var documento = new SelectorDocumento(propietario);
                string temporal = Path.GetTempFileName();
                try
                {
                    File.WriteAllText(temporal, "Sintético");
                    documento.Elegir(temporal);
                    Assert.Equal(Path.GetFileName(temporal), documento.Nombre);
                    documento.Retirar();
                    Assert.Null(documento.Nombre);
                }
                finally
                {
                    File.Delete(temporal);
                }

                Window[] dialogos =
                [
                    new EditarCatalogoWindow(propietario, CatalogoInventario.Tallas, new FilaCatalogo(1, "M", ""),
                        (_, _) => throw new InvalidOperationException("Cancelar no debe guardar.")),
                    new ProductoWindow(propietario, producto, [], _ => throw new InvalidOperationException("Cancelar no debe guardar."),
                        _ => throw new InvalidOperationException("Sin imagen no se consulta."), CancellationToken.None),
                    new Window { Owner = propietario, Content = new ProductosView(), Width = 800, Height = 600 },
                    new Window { Owner = propietario, Content = new ProveedoresView(), Width = 800, Height = 600 },
                    new Window { Owner = propietario, Content = new ComprasView(), Width = 800, Height = 600 },
                    ProveedoresView.EditorProveedor(propietario, [], null, new ClienteAdquisiciones(contexto), CancellationToken.None),
                    FormularioCompra.Crear(propietario, contexto, new ClienteAdquisiciones(contexto), CancellationToken.None),
                    MovimientosView.CrearFormulario(propietario, contexto, admin: true, CancellationToken.None),
                    PrestamosView.CrearFormulario(propietario, contexto,
                        new Rerum.Desktop.Modules.Prestamos.Services.ClientePrestamosApi(contexto.Cliente), CancellationToken.None),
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

                var rechazada = new VentanaAdquisiciones(propietario, "Guardar adquisición");
                rechazada.AgregarAcciones("Guardar", () => Task.FromException<bool>(new ApiClienteException("Conflicto de prueba")));
                var probarRechazo = rechazada.Dispatcher.InvokeAsync(() =>
                {
                    try
                    {
                        var guardar = ElementosVisuales(rechazada).OfType<Button>()
                            .Single(item => Equals(item.Content, "Guardar"));
                        guardar.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                        Assert.Equal("Conflicto de prueba", rechazada.Mensaje.Text);
                        Assert.True(rechazada.IsVisible);
                        Assert.True(propietario.IsVisible);
                    }
                    finally
                    {
                        rechazada.Close();
                    }
                }, DispatcherPriority.ApplicationIdle);
                Assert.False(rechazada.ShowDialog());
                probarRechazo.Task.GetAwaiter().GetResult();

                VerificarEdicionDeLinea(propietario);
                VerificarDistribucion(propietario);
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

    private static void VerificarDistribucion(Window propietario)
    {
        var linea = new DetalleCompraDto { Id = 17, CodigoBarras = "GUANTES", Cantidad = 5 };
        var producto = new DetalleProductoDto(new ProductoDto { CodigoBarras = "GUANTES", Nombre = "Guantes" },
            [], [], [new TallaAsignadaDto(1, "S", 10)], []);
        var ventana = DistribuirCompraPorTallas.Crear(propietario, [(linea, producto)],
            [new TallaDto { Id = 1, Nombre = "S" }, new TallaDto { Id = 2, Nombre = "M" }],
            _ => throw new InvalidOperationException("Cancelar no debe aprobar."));
        var validar = ventana.Dispatcher.InvokeAsync(() =>
        {
            try
            {
                var controles = ElementosVisuales(ventana).ToArray();
                var aprobar = controles.OfType<Button>().Single(item => Equals(item.Content, "Aprobar compra"));
                Assert.False(aprobar.IsEnabled);
                var tallas = Assert.Single(controles.OfType<ComboBox>());
                var cantidad = Assert.Single(controles.OfType<TextBox>());
                var agregar = controles.OfType<Button>().Single(item => Equals(item.Content, "Añadir talla"));
                tallas.SelectedIndex = 1;
                cantidad.Text = "5";
                agregar.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Assert.True(aprobar.IsEnabled);
                Assert.Contains(controles.OfType<TextBlock>(), item => item.Text.Contains("Diferencia: 0", StringComparison.Ordinal));
            }
            finally
            {
                ventana.Close();
            }
        }, DispatcherPriority.ApplicationIdle);
        Assert.False(ventana.ShowDialog());
        validar.Task.GetAwaiter().GetResult();
    }

    private static void VerificarEdicionDeLinea(Window propietario)
    {
        var producto = new DetalleProductoDto(new ProductoDto { CodigoBarras = "C-SINT", Nombre = "Consumible", Tipo = "Consumible" },
            [], [new MedidaDto { Id = 1, Nombre = "Litro" }], [], []);
        var original = new FormularioCompra.FilaCompra("Consumible", "Consumible",
            new DetalleCompraRequest { CodigoBarras = "C-SINT", Cantidad = 3, PrecioUnitario = 2 });

        FormularioCompra.FilaCompra? Editar(bool guardar)
        {
            var interaccion = propietario.Dispatcher.InvokeAsync(() =>
            {
                var ventana = propietario.OwnedWindows.OfType<VentanaAdquisiciones>().Single(item => item.IsVisible);
                try
                {
                    var entradas = ElementosVisuales(ventana).OfType<TextBox>().Where(campo => campo.IsVisible).ToArray();
                    Assert.Equal("3", entradas[0].Text);
                    Assert.Equal("2", entradas[1].Text);
                    entradas[0].Text = "4";
                    entradas[1].Text = "5";
                    if (guardar)
                    {
                        var boton = ElementosVisuales(ventana).OfType<Button>()
                            .Single(item => Equals(item.Content, "Actualizar línea"));
                        boton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                    }
                }
                finally
                {
                    if (ventana.IsVisible)
                    {
                        ventana.Close();
                    }
                }
            }, DispatcherPriority.ApplicationIdle);
            var resultado = FormularioCompra.EditarLinea(propietario, producto, [], [], [], original);
            interaccion.Task.GetAwaiter().GetResult();
            return resultado;
        }

        Assert.Null(Editar(guardar: false));
        Assert.Equal(3m, original.Cantidad);
        Assert.Equal(6m, original.Monto);
        var editada = Assert.IsType<FormularioCompra.FilaCompra>(Editar(guardar: true));
        Assert.Equal(4m, editada.Cantidad);
        Assert.Equal(20m, editada.Monto);
        Assert.Equal(original.Datos.CodigoBarras, editada.Datos.CodigoBarras);
    }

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

    [Fact]
    public Task CambiarVistaDePrestamosCancelaLaConsultaAnterior()
        => EntornoWpfSta.EjecutarAsync(() =>
        {
            var transporte = new TransportePrestamosPendiente();
            using var cliente = new ClienteApi(transporte, TimeSpan.FromMinutes(1));
            var sesion = new AlmacenSesionEnMemoria();
            sesion.Establecer("token-sintetico", new UsuarioDto { Activo = true, Rol = "r_admin" }, new Uri("https://rerum.local"));
            var contexto = new ContextoModulo(new ClienteModuloApi(cliente), sesion);
            var prestamo = new PrestamosView { DataContext = new PrestamosModulo(contexto, "Préstamos") };
            var devolucion = new PrestamosView { DataContext = new PrestamosModulo(contexto, "Devoluciones") };
            var host = new ContentControl { Content = prestamo };
            var ventana = new Window { Content = host, Width = 800, Height = 600, ShowActivated = false, ShowInTaskbar = false };
            try
            {
                ventana.Show();
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                var anterior = Assert.Single(transporte.Consultas);
                host.Content = devolucion;
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                Assert.True(anterior.IsCancellationRequested);
                Assert.Equal("Devoluciones", Assert.IsType<TextBlock>(devolucion.FindName("Titulo")).Text);
                Assert.Equal(Visibility.Collapsed, Assert.IsType<Border>(devolucion.FindName("PanelCrear")).Visibility);
            }
            finally
            {
                ventana.Close();
            }
        });

    private sealed class TransportePrestamosPendiente : HttpMessageHandler
    {
        public List<CancellationToken> Consultas { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Consultas.Add(cancellationToken);
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken).ConfigureAwait(false);
            throw new InvalidOperationException("La prueba debe cancelar la consulta.");
        }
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
        var ventana = new MainWindow(conexion, sesion, auditoria, new ContextoModulo(new ClienteModuloApi(cliente), almacen));
        ventana.Measure(new Size(1000, 700));
        var shell = Assert.IsType<ShellViewModel>(ventana.DataContext);
        var inicio = Assert.IsType<DashboardView>(ventana.FindName("ModuloInicio"));
        var rutasInicio = new Dictionary<string, ContentControl>
        {
            ["Productos"] = Assert.IsType<ContentControl>(ventana.FindName("ModuloProductos")),
            ["Categorías y áreas"] = Assert.IsType<ContentControl>(ventana.FindName("ModuloCatalogos")),
            ["Alertas de stock"] = Assert.IsType<ContentControl>(ventana.FindName("ModuloAlertasStock")),
            ["Reportes"] = Assert.IsType<ContentControl>(ventana.FindName("ModuloReportes")),
            ["Compras"] = Assert.IsType<ContentControl>(ventana.FindName("ModuloCompras")),
            ["Movimientos"] = Assert.IsType<ContentControl>(ventana.FindName("ModuloMovimientos")),
            ["Préstamos"] = Assert.IsType<ContentControl>(ventana.FindName("ModuloPrestamos")),
            ["Devoluciones"] = Assert.IsType<ContentControl>(ventana.FindName("ModuloDevoluciones"))
        };
        foreach ((string titulo, ContentControl vista) in rutasInicio)
        {
            shell.Ruta = Assert.Single(shell.Rutas, ruta => ruta.Titulo == titulo);
            Assert.Equal(Visibility.Collapsed, inicio.Visibility);
            Assert.Equal(Visibility.Visible, vista.Visibility);
            Assert.All(rutasInicio.Where(par => par.Key != titulo), par => Assert.Equal(Visibility.Collapsed, par.Value.Visibility));
        }

        shell.Ruta = Assert.Single(shell.Rutas, ruta => ruta.Titulo == "Inicio");
        Assert.Equal(Visibility.Visible, inicio.Visibility);
        Assert.All(rutasInicio.Values, vista => Assert.Equal(Visibility.Collapsed, vista.Visibility));
        var modulo = Assert.IsType<ContentControl>(ventana.FindName("ModuloAuditoria"));
        var prestamos = Assert.IsType<ContentControl>(ventana.FindName("ModuloPrestamos"));
        var devoluciones = Assert.IsType<ContentControl>(ventana.FindName("ModuloDevoluciones"));
        var rutaPrestamos = Assert.Single(shell.Rutas, item => item.Titulo == "Préstamos");
        var rutaDevoluciones = Assert.Single(shell.Rutas, item => item.Titulo == "Devoluciones");
        for (int i = 0; i < 3; i++)
        {
            shell.Ruta = rutaPrestamos;
            Assert.Equal("Préstamos", Assert.IsType<PrestamosModulo>(prestamos.Content).Ruta);
            Assert.Null(devoluciones.Content);
            shell.Ruta = rutaDevoluciones;
            Assert.Equal("Devoluciones", Assert.IsType<PrestamosModulo>(devoluciones.Content).Ruta);
            Assert.Null(prestamos.Content);
        }
        shell.NavegarA("Pr\u00E9stamos", "ATRASADO");
        Assert.Equal("ATRASADO", Assert.IsType<PrestamosModulo>(prestamos.Content).EstadoInicial);
        shell.NavegarA("Inicio");
        shell.NavegarA("Pr\u00E9stamos");
        Assert.Null(Assert.IsType<PrestamosModulo>(prestamos.Content).EstadoInicial);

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
