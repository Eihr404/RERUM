using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using Rerum.Desktop.Services.Conexion;

namespace Rerum.Desktop.ViewModels;

internal sealed class ConfiguracionConexionViewModel : INotifyPropertyChanged
{
    private const string Instruccion = "Indica el servidor y el puerto para comprobar la conexión.";
    private readonly ConexionViewModel _conexion;
    private CancellationTokenSource? _operacion;
    private string _servidor;
    private string _puerto;
    private string _protocolo;
    private string _resultado = Instruccion;

    public ConfiguracionConexionViewModel(ConexionViewModel conexion)
    {
        _conexion = conexion;
        Uri? direccion = conexion.Configuracion?.DireccionBase;
        _servidor = direccion?.IdnHost ?? string.Empty;
        _puerto = (direccion?.Port ?? 443).ToString(CultureInfo.InvariantCulture);
        _protocolo = direccion?.Scheme ?? Uri.UriSchemeHttps;
        Probar = new ComandoVisual(() => _ = EjecutarAsync(guardar: false), () => Editable);
        Guardar = new ComandoVisual(() => _ = EjecutarAsync(guardar: true), () => Editable);
        CancelarOperacion = new ComandoVisual(Cancelar, () => !Editable);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? Guardado;

    public IReadOnlyList<OpcionProtocolo> Protocolos { get; } = ConfiguracionServidor.PermiteHttpDeDesarrollo
        ? [new(Uri.UriSchemeHttps, "HTTPS"), new(Uri.UriSchemeHttp, "HTTP (solo salud en Debug)")]
        : [new(Uri.UriSchemeHttps, "HTTPS")];

    public ComandoVisual Probar { get; }
    public ComandoVisual Guardar { get; }
    public ComandoVisual CancelarOperacion { get; }
    public bool Editable => _operacion is null;

    public string Servidor
    {
        get => _servidor;
        set => Editar(ref _servidor, value);
    }

    public string Puerto
    {
        get => _puerto;
        set => Editar(ref _puerto, value);
    }

    public string Protocolo
    {
        get => _protocolo;
        set => Editar(ref _protocolo, value);
    }

    public string Resultado
    {
        get => _resultado;
        private set
        {
            _resultado = value;
            Notificar();
        }
    }

    public void Cancelar() => _operacion?.Cancel();

    private async Task EjecutarAsync(bool guardar)
    {
        if (!int.TryParse(Puerto, NumberStyles.None, CultureInfo.InvariantCulture, out int puerto)
            || !ConfiguracionServidor.IntentarCrear(Servidor, puerto, Protocolo, out var configuracion))
        {
            Resultado = "Revisa el nombre o la dirección IP, el protocolo y el puerto (1 a 65535).";
            return;
        }

        using var operacion = new CancellationTokenSource();
        _operacion = operacion;
        ActualizarComandos();
        try
        {
            if (guardar)
            {
                Resultado = "Guardando configuración…";
                await _conexion.GuardarAsync(configuracion, operacion.Token);
                Guardado?.Invoke(this, EventArgs.Empty);
                return;
            }

            Resultado = ConexionViewModel.Describir(EstadoConexion.Comprobando, configuracion);
            EstadoConexion estado = await _conexion.ProbarAsync(configuracion, operacion.Token);
            Resultado = ConexionViewModel.Describir(estado, configuracion);
        }
        catch (OperationCanceledException) when (operacion.IsCancellationRequested)
        {
            Resultado = "Operación cancelada.";
        }
        catch (Exception ex) when (guardar && ex is (IOException or UnauthorizedAccessException))
        {
            Resultado = "No se pudo guardar la configuración local. Revisa los permisos e inténtalo de nuevo.";
        }
        finally
        {
            _operacion = null;
            ActualizarComandos();
        }
    }

    private void Editar(ref string campo, string valor, [CallerMemberName] string? propiedad = null)
    {
        if (!string.Equals(campo, valor, StringComparison.Ordinal))
        {
            campo = valor;
            Resultado = Instruccion;
            Notificar(propiedad);
        }
    }

    private void ActualizarComandos()
    {
        Notificar(nameof(Editable));
        Probar.Actualizar();
        Guardar.Actualizar();
        CancelarOperacion.Actualizar();
    }

    private void Notificar([CallerMemberName] string? propiedad = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propiedad));

    internal sealed record OpcionProtocolo(string Valor, string Etiqueta);
}
