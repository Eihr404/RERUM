using System.Net;
using System.Net.Http;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Rerum.Contracts.Usuarios;
using Rerum.Desktop.Modules.Productos;
using Rerum.Desktop.Services;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.Tests;

public sealed class SelectorCodigoTests
{
    [Theory]
    [InlineData("Activo")]
    [InlineData("Consumible")]
    public Task SelectorCompartidoBuscaPorNombreYEjecutaCodigoExactoConEnter(string tipo)
        => EntornoWpfSta.EjecutarAsync(() =>
        {
            var transporte = new ProductosPrueba(tipo);
            using var cliente = new ClienteApi(transporte, TimeSpan.FromSeconds(10));
            var sesion = new AlmacenSesionEnMemoria();
            sesion.Establecer("token-sintetico", new UsuarioDto { Activo = true, Rol = "r_admin" }, new Uri("https://rerum.local"));
            using var selector = new SelectorProductos
            {
                DataContext = new ContextoModulo(new ClienteModuloApi(cliente), sesion),
                TipoRequerido = tipo,
                EstadoRequerido = "DISPONIBLE",
                ExigirCodigoInequivoco = true
            };
            var ventana = new Window { Width = 850, Height = 550, Content = selector, ShowInTaskbar = false };
            try
            {
                ventana.Show();
                ProcesarCola();
                var entrada = Assert.IsType<TextBox>(selector.FindName("Texto"));
                entrada.Text = "Nombre";
                Assert.IsType<Button>(selector.FindName("BuscarProductos")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                ProcesarCola();
                Assert.Contains(transporte.Rutas, ruta => ruta.Contains("buscar=Nombre", StringComparison.Ordinal));
                Assert.Null(selector.Seleccion);

                selector.PrepararEscaneo();
                BuscarConEnter("COMERCIAL");
                Assert.Equal("INT-01", selector.Seleccion?.CodigoBarras);
                Assert.Contains(transporte.Rutas, ruta => ruta.Contains("codigo=COMERCIAL&seleccion=true", StringComparison.Ordinal));
                selector.PrepararEscaneo();
                Assert.True(entrada.IsFocused);
                BuscarConEnter("INT-01");
                Assert.Equal("INT-01", selector.Seleccion?.CodigoBarras);
                BuscarConEnter("INEXISTENTE");
                Assert.Null(selector.Seleccion);
                Assert.Contains("No se encontró", Assert.IsType<TextBlock>(selector.FindName("Mensaje")).Text, StringComparison.Ordinal);
                BuscarConEnter("NO-ELEGIBLE");
                Assert.Null(selector.Seleccion);
                Assert.Contains("no es elegible", Assert.IsType<TextBlock>(selector.FindName("Mensaje")).Text, StringComparison.Ordinal);

                void BuscarConEnter(string codigo)
                {
                    entrada.Text = codigo;
                    var origen = PresentationSource.FromVisual(entrada)!;
                    entrada.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, origen, 0, Key.Enter)
                    {
                        RoutedEvent = Keyboard.KeyDownEvent
                    });
                    ProcesarCola();
                }
            }
            finally
            {
                ventana.Close();
            }
        });

    private static void ProcesarCola() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    private sealed class ProductosPrueba(string tipo) : HttpMessageHandler
    {
        public List<string> Rutas { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!;
            Rutas.Add(url.PathAndQuery);
            bool inexistente = url.Query.Contains("INEXISTENTE", StringComparison.Ordinal);
            string estado = url.Query.Contains("NO-ELEGIBLE", StringComparison.Ordinal) ? "BAJA" : "DISPONIBLE";
            string producto = $$"""{"codigoBarras":"INT-01","nombre":"Nombre","tipo":"{{tipo}}","estado":"{{estado}}","esActivo":{{(tipo == "Activo" ? "true" : "false")}},"cantidadActual":1}""";
            string contenido = url.AbsolutePath switch
            {
                "/api/productos/detalle" => $$"""{"producto":{{producto}},"codigosProveedor":[],"medidas":[],"tallas":[],"fechas":[]}""",
                "/api/productos/categorias" => """{"elementos":[],"total":0}""",
                _ => $$"""{"elementos":[{{producto}}],"total":1}"""
            };
            return Task.FromResult(new HttpResponseMessage(inexistente ? HttpStatusCode.NotFound : HttpStatusCode.OK)
            {
                Content = new StringContent(contenido, Encoding.UTF8, "application/json")
            });
        }
    }
}
