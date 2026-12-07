using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Rerum.IntegrationTests;

/// <summary>Servidor efímero con un certificado sintético comprobado exclusivamente en pruebas.</summary>
internal sealed class ServidorHttpsPruebas : IDisposable
{
    private readonly X509Certificate2 _certificado = CrearCertificado();

    public void Configurar(WebApplicationBuilder builder)
        => builder.WebHost.ConfigureKestrel(opciones => opciones.Listen(IPAddress.Loopback, 0,
            escucha => escucha.UseHttps(_certificado)));

    public HttpClient CrearCliente(WebApplication aplicacion)
    {
        var transporte = new HttpClientHandler
        {
            ServerCertificateCustomValidationCallback = (_, certificado, _, errores) =>
                certificado is not null
                && (errores & (SslPolicyErrors.RemoteCertificateNameMismatch | SslPolicyErrors.RemoteCertificateNotAvailable)) == 0
                && certificado.RawData.AsSpan().SequenceEqual(_certificado.RawData)
        };
        return new HttpClient(transporte) { BaseAddress = new Uri(aplicacion.Urls.Single()) };
    }

    public void Dispose() => _certificado.Dispose();

    private static X509Certificate2 CrearCertificado()
    {
        using RSA clave = RSA.Create(2048);
        var solicitud = new CertificateRequest("CN=RERUM pruebas", clave, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var nombres = new SubjectAlternativeNameBuilder();
        nombres.AddIpAddress(IPAddress.Loopback);
        solicitud.CertificateExtensions.Add(nombres.Build());
        using X509Certificate2 efimero = solicitud.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddHours(1));
        if (!OperatingSystem.IsWindows())
        {
            return new X509Certificate2(efimero);
        }

        // Schannel requiere una clave con respaldo del proveedor durante el handshake.
        // La clave sintética se libera al desechar el certificado y no se instala en el almacén de confianza.
        byte[] pkcs12 = efimero.Export(X509ContentType.Pkcs12);
        try
        {
            return X509CertificateLoader.LoadPkcs12(pkcs12, password: null, X509KeyStorageFlags.UserKeySet);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pkcs12);
        }
    }
}
