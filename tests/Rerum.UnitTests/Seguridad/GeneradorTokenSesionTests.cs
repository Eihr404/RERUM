using System.Text;
using Rerum.Application.Seguridad;

namespace Rerum.UnitTests.Seguridad;

public sealed class GeneradorTokenSesionTests
{
    private readonly GeneradorTokenSesion _generador = new();

    [Fact]
    public void GenerarProduceTokensDistintosYAptosParaUrl()
    {
        string primero = _generador.Generar();
        string segundo = _generador.Generar();

        Assert.False(string.IsNullOrWhiteSpace(primero));
        Assert.NotEqual(primero, segundo);
        Assert.DoesNotContain('+', primero);
        Assert.DoesNotContain('/', primero);
        Assert.DoesNotContain('=', primero);
    }

    [Fact]
    public void CalcularHashEsDeterministaYDe256Bits()
    {
        string token = "token-de-prueba";

        string primero = _generador.CalcularHash(token);
        string segundo = _generador.CalcularHash(token);

        Assert.Equal(primero, segundo);
        Assert.Equal(32, Convert.FromBase64String(primero).Length);
    }

    [Fact]
    public void TokensDistintosProducenHashesDistintos()
    {
        string hashPrimero = _generador.CalcularHash("token-uno");
        string hashSegundo = _generador.CalcularHash("token-dos");

        Assert.NotEqual(hashPrimero, hashSegundo);
    }

    [Fact]
    public void GenerarProduceUnTokenDeAlMenos256Bits()
    {
        string token = _generador.Generar();

        string base64 = token.Replace('-', '+').Replace('_', '/');
        string relleno = new('=', (4 - (base64.Length % 4)) % 4);
        byte[] bytes = Convert.FromBase64String(base64 + relleno);

        Assert.Equal(GeneradorTokenSesion.LongitudTokenBytes, bytes.Length);
        Assert.True(Encoding.UTF8.GetByteCount(token) > 0);
    }

    [Fact]
    public void CalcularHashRechazaUnTokenVacio()
    {
        Assert.Throws<ArgumentException>(() => _generador.CalcularHash(string.Empty));
    }
}
