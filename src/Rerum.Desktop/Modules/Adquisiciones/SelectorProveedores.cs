using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Rerum.Contracts.Catalogos;
using Rerum.Desktop.Services;
using static Rerum.Desktop.Modules.Adquisiciones.ControlesAdquisiciones;

namespace Rerum.Desktop.Modules.Adquisiciones;

internal sealed class SelectorProveedores : UserControl
{
    private readonly ClienteAdquisiciones _cliente;
    private readonly CancellationToken _vigencia;
    private readonly TextBox _texto = Texto(100);
    private readonly ComboBox _areas = new() { DisplayMemberPath = "Nombre", SelectedValuePath = "Id", MinWidth = 160 };
    private readonly TextBlock _mensaje = new() { TextWrapping = TextWrapping.Wrap };
    private readonly DataGrid _tabla = Tabla(("Código", "Codigo"), ("Proveedor", "Nombre"), ("Área", "AreaProveedor"),
        ("Teléfono", "Telefono"), ("Correo", "CorreoContacto"), ("Entrega (días)", "LeadTimeDias"));
    private int _pagina = 1;
    private int _total;
    private bool _cargando;

    internal ProveedorDto? Seleccion => _tabla.SelectedItem as ProveedorDto;
    internal IReadOnlyList<AreaProveedorDto> Areas { get; private set; } = [];

    internal SelectorProveedores(ClienteAdquisiciones cliente, CancellationToken vigencia)
    {
        _cliente = cliente;
        _vigencia = vigencia;
        var panel = new StackPanel();
        var filtros = new WrapPanel();
        _texto.Width = 180;
        Campo(filtros, "Proveedor", _texto);
        Campo(filtros, "Área", _areas);
        filtros.Children.Add(Boton("Buscar", async (_, _) => await ActualizarAsync(1)));
        panel.Children.Add(filtros);
        panel.Children.Add(_tabla);
        panel.Children.Add(_mensaje);
        var paginas = new WrapPanel();
        paginas.Children.Add(Boton("Anterior", async (_, _) => { if (_pagina > 1) { await ActualizarAsync(_pagina - 1); } }));
        paginas.Children.Add(Boton("Siguiente", async (_, _) => { if (_pagina < _total) { await ActualizarAsync(_pagina + 1); } }));
        panel.Children.Add(paginas);
        Content = panel;
        Loaded += async (_, _) => await ActualizarAsync(1, cargarAreas: true);
    }

    internal async Task ActualizarAsync(int pagina = 1, bool cargarAreas = false)
    {
        if (_cargando || _vigencia.IsCancellationRequested)
        {
            return;
        }

        _cargando = true;
        _mensaje.Text = "Cargando proveedores…";
        try
        {
            if (cargarAreas)
            {
                Areas = await _cliente.AreasAsync(_vigencia);
                _areas.ItemsSource = new[] { new AreaProveedorDto { Nombre = "Todas" } }.Concat(Areas);
                _areas.SelectedIndex = 0;
            }

            int? area = _areas.SelectedValue is int id && id > 0 ? id : null;
            var datos = await _cliente.ProveedoresAsync(_texto.Text, area, pagina, _vigencia);
            _tabla.ItemsSource = datos.Elementos;
            _pagina = datos.Pagina;
            _total = datos.TotalPaginas;
            _mensaje.Text = datos.Total == 0 ? "No hay proveedores para estos filtros."
                : string.Create(CultureInfo.CurrentCulture, $"Página {_pagina} de {_total}");
        }
        catch (ApiClienteException error)
        {
            _mensaje.Text = error.Message;
        }
        catch (OperationCanceledException)
        {
            _mensaje.Text = "Consulta cancelada.";
        }
        finally
        {
            _cargando = false;
        }
    }
}
