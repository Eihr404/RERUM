using System.Diagnostics.CodeAnalysis;
using System.Net;

namespace Rerum.Desktop.Services.Conexion;

public sealed record ConfiguracionServidor
{
    private ConfiguracionServidor(Uri direccionBase) => DireccionBase = direccionBase;

#if DEBUG
    public static bool PermiteHttpDeDesarrollo => true;
#else
    public static bool PermiteHttpDeDesarrollo => false;
#endif

    public Uri DireccionBase { get; }

    public static bool IntentarDesdeHttps(string? valor, [NotNullWhen(true)] out ConfiguracionServidor? configuracion)
    {
        configuracion = null;
        return Uri.TryCreate(valor, UriKind.Absolute, out Uri? uri)
            && uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo.Length == 0
            && uri.PathAndQuery == "/" && uri.Fragment.Length == 0
            && IntentarCrear(uri.IdnHost, uri.Port, uri.Scheme, out configuracion);
    }

    public static bool IntentarCrear(
        string? servidor,
        int puerto,
        string? protocolo,
        [NotNullWhen(true)] out ConfiguracionServidor? configuracion)
    {
        configuracion = null;
        string host = servidor?.Trim() ?? string.Empty;
        bool protocoloPermitido = protocolo == Uri.UriSchemeHttps
            || (PermiteHttpDeDesarrollo && protocolo == Uri.UriSchemeHttp);

        if (!protocoloPermitido || puerto is < 1 or > 65535 || host.Length is 0 or > 253
            || host.AsSpan().ContainsAny("@/\\?#%".AsSpan()))
        {
            return false;
        }

        if (Uri.CheckHostName(host) == UriHostNameType.IPv6)
        {
            if (!IPAddress.TryParse(host, out IPAddress? ip))
            {
                return false;
            }

            host = ip.ToString();
        }
        else if (Uri.CheckHostName(host) is not (UriHostNameType.Dns or UriHostNameType.IPv4))
        {
            return false;
        }

        var direccion = new UriBuilder(protocolo!, host, puerto);
        if (!Uri.TryCreate(direccion.ToString(), UriKind.Absolute, out Uri? uri))
        {
            return false;
        }

        configuracion = new ConfiguracionServidor(uri);
        return true;
    }
}
