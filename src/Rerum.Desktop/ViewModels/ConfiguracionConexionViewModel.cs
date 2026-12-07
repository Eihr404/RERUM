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
    private readonly Func<string, bool, bool> _confirmarCambio;
    private readonly Func<Func<Task>, Task>? _cambiarConSesion;
    private CancellationTokenSource? _operacion;
    private (Uri Destino, EstadoConexion Estado)? _ultimaPrueba;
    private string _servidor;
    private string _puerto;
    private string _protocolo;
    private string _resultado = Instruccion;

    public ConfiguracionConexionViewModel(ConexionViewModel conexion, Func<string, bool, bool> confirmarCambio,
        Func<Func<Task>, Task>? cambiarConSesion = null)
    {
        _conexion = conexion;
        _confirmarCambio = confirmarCambio;
        _cambiarConSesion = cambiarConSesion;
        Uri? direccion = conexion.Configuracion?.DireccionBase;
        _servidor = direccion?.IdnHost ?? string.Empty;
        _puerto = (direccion?.Port ?? 443).ToString(CultureInfo.InvariantCulture);
        _protocolo = direccion?.Scheme ?? Uri.UriSchemeHttps;
        Probar = new ComandoVisual(() => _ = EjecutarAsync(guardar: false), () => Editable);
        Guardar = new ComandoVisual(() => _ = EjecutarAsync(guardar: true), () => Editable);
        CancelarOperacion = new ComandoVisual(Cancelar, () => !Editable && !Guardando);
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
    public bool Guardando { get; private set; }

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

    public void Cancelar()
    {
        if (!Guardando)
        {
            _operacion?.Cancel();
        }
    }

    internal async Task EjecutarAsync(bool guardar)
    {
        if (!Editable)
        {
            return;
        }

        if (!int.TryParse(Puerto, NumberStyles.None, CultureInfo.InvariantCulture, out int puerto)
            || !ConfiguracionServidor.IntentarCrear(Servidor, puerto, Protocolo, out var configuracion))
        {
            Resultado = "Revisa el nombre o la dirección IP, el protocolo y el puerto (1 a 65535).";
            return;
        }

        bool cambiaDestino = _conexion.Configuracion?.DireccionBase != configuracion.DireccionBase;
        bool cerrarSesion = cambiaDestino && _cambiarConSesion is not null;
        bool destinoNoDisponible = cambiaDestino && _ultimaPrueba is { } prueba
            && prueba.Destino == configuracion.DireccionBase && prueba.Estado != EstadoConexion.Disponible;
        using var operacion = new CancellationTokenSource();
        _operacion = operacion;
        ActualizarComandos();
        bool guardado = false;
        try
        {
            if (guardar)
            {
                if ((cerrarSesion || destinoNoDisponible)
                    && !_confirmarCambio(MensajeCambio(cerrarSesion, destinoNoDisponible), destinoNoDisponible))
                {
                    Resultado = "Cambio cancelado.";
                    return;
                }

                operacion.Token.ThrowIfCancellationRequested();
                Guardando = true;
                ActualizarComandos();
                Resultado = cerrarSesion ? "Cerrando sesión en el servidor anterior…" : "Guardando configuración…";
                Task PersistirAsync()
                {
                    if (cerrarSesion)
                    {
                        _conexion.CancelarOperacionesDestino();
                    }

                    return _conexion.GuardarAsync(configuracion, operacion.Token);
                }

                await (cerrarSesion ? _cambiarConSesion!(PersistirAsync) : PersistirAsync());
                guardado = true;
            }
            else
            {
                Resultado = ConexionViewModel.Describir(EstadoConexion.Comprobando, configuracion);
                EstadoConexion estado = await _conexion.ProbarAsync(configuracion, operacion.Token);
                _ultimaPrueba = (configuracion.DireccionBase, estado);
                Resultado = ConexionViewModel.Describir(estado, configuracion);
            }
        }
        catch (OperationCanceledException)
        {
            Resultado = "Operación cancelada.";
        }
        catch (Exception ex) when (guardar && ex is (IOException or UnauthorizedAccessException))
        {
            Resultado = "No se pudo guardar la configuración local. Revisa los permisos e inténtalo de nuevo.";
        }
        finally
        {
            Guardando = false;
            _operacion = null;
            ActualizarComandos();
        }

        if (guardado)
        {
            Guardado?.Invoke(this, EventArgs.Empty);
        }
    }

    private static string MensajeCambio(bool cerrarSesion, bool destinoNoDisponible)
    {
        string mensaje = cerrarSesion
            ? "Cambiar de servidor cerrará tu sesión local. Si el servidor anterior no responde, su cierre remoto quedará sin confirmar. "
            : string.Empty;
        return mensaje + (destinoNoDisponible
            ? "La última comprobación indicó que el destino no está disponible. Puedes cancelar o guardar de todos modos."
            : "¿Deseas guardar el nuevo destino?");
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
