using Rerum.Application.Seguridad;
using Rerum.Domain.Comun;

namespace Rerum.UnitTests.Seguridad;

public sealed class ServicioPasswordTests
{
    private const string HashDelScript =
        "PBKDF2-SHA256:600000:/go/tMKQl1HAR3NWLmoTeg==:BJ7RawUY4NKVsEJShqrTKKloF3NpMHEuiyISW+jXyM0=";

    private readonly ServicioPassword _servicio = new();

    [Fact]
    public void GenerarProduceElFormatoAcordado()
    {
        string hash = _servicio.Generar("ClaveSegura2026!");

        string[] segmentos = hash.Split(':');

        Assert.Equal(4, segmentos.Length);
        Assert.Equal(PoliticaPassword.Prefijo, segmentos[0]);
        Assert.Equal("600000", segmentos[1]);
        Assert.Equal(PoliticaPassword.LongitudSal, Convert.FromBase64String(segmentos[2]).Length);
        Assert.Equal(PoliticaPassword.LongitudHash, Convert.FromBase64String(segmentos[3]).Length);
    }

    [Fact]
    public void VerificarAceptaLaContrasenaCorrecta()
    {
        string hash = _servicio.Generar("ClaveSegura2026!");

        ResultadoVerificacionPassword resultado = _servicio.Verificar("ClaveSegura2026!", hash);

        Assert.True(resultado.EsValida);
        Assert.False(resultado.NecesitaRehash);
    }

    [Fact]
    public void VerificarRechazaUnaContrasenaIncorrecta()
    {
        string hash = _servicio.Generar("ClaveSegura2026!");

        ResultadoVerificacionPassword resultado = _servicio.Verificar("ClaveSegura2027!", hash);

        Assert.False(resultado.EsValida);
    }

    [Fact]
    public void GenerarUsaUnaSalAleatoriaPorContrasena()
    {
        string primero = _servicio.Generar("ClaveSegura2026!");
        string segundo = _servicio.Generar("ClaveSegura2026!");

        Assert.NotEqual(primero, segundo);
        Assert.True(_servicio.Verificar("ClaveSegura2026!", primero).EsValida);
        Assert.True(_servicio.Verificar("ClaveSegura2026!", segundo).EsValida);
    }

    [Fact]
    public void VerificarAceptaUnHashGeneradoPorElScriptPowerShell()
    {
        ResultadoVerificacionPassword resultado = _servicio.Verificar("PruebaRerum2026!", HashDelScript);

        Assert.True(resultado.EsValida);
        Assert.False(resultado.NecesitaRehash);
    }

    [Fact]
    public void VerificarRechazaUnaContrasenaDistintaAlHashDelScript()
    {
        ResultadoVerificacionPassword resultado = _servicio.Verificar("OtraClave2026!", HashDelScript);

        Assert.False(resultado.EsValida);
    }

    [Fact]
    public void NecesitaRehashEsFalsoParaLosParametrosActuales()
    {
        string hash = _servicio.Generar("ClaveSegura2026!");

        Assert.False(_servicio.NecesitaRehash(hash));
    }

    [Fact]
    public void VerificarAceptaUnVectorPowerShellConCaracteresNoAscii()
    {
        // Vector sintético generado con scripts/Generar-HashPassword.ps1.
        const string hash =
            "PBKDF2-SHA256:600000:JdFlR3H0mf8oQQfGSJ0+9A==:LErFDA8eq8KoGAHZnaFhup4LLPfcRqQfFxCEuKzDdYc=";

        Assert.True(_servicio.Verificar("Fixture-Rerum-ñé漢", hash).EsValida);
        Assert.False(_servicio.Verificar("Fixture-Rerum-ne漢", hash).EsValida);
    }

    [Theory]
    [InlineData(100_000, 16, 32)]
    [InlineData(599_999, 16, 32)]
    [InlineData(600_001, 16, 32)]
    [InlineData(6_000_000, 16, 32)]
    [InlineData(600_000, 8, 32)]
    [InlineData(600_000, 15, 32)]
    [InlineData(600_000, 17, 32)]
    [InlineData(600_000, 64, 32)]
    [InlineData(600_000, 16, 1)]
    [InlineData(600_000, 16, 31)]
    [InlineData(600_000, 16, 33)]
    [InlineData(600_000, 16, 128)]
    public void VerificarRechazaParametrosNoAutorizados(int iteraciones, int longitudSal, int longitudHash)
    {
        string[] segmentos = HashDelScript.Split(':');
        byte[] sal = Convert.FromBase64String(segmentos[2]);
        byte[] hash = Convert.FromBase64String(segmentos[3]);
        Array.Resize(ref sal, longitudSal);
        Array.Resize(ref hash, longitudHash);
        string alterado =
            FormattableString.Invariant($"PBKDF2-SHA256:{iteraciones}:{Convert.ToBase64String(sal)}:{Convert.ToBase64String(hash)}");

        Assert.Equal(ResultadoVerificacionPassword.Incorrecta, _servicio.Verificar("PruebaRerum2026!", alterado));
        Assert.False(_servicio.NecesitaRehash(alterado));
    }

    [Fact]
    public void VerificarRechazaUnHashNuloSinExcepcion()
    {
        ResultadoVerificacionPassword resultado = _servicio.Verificar("ClaveSegura2026!", null);

        Assert.False(resultado.EsValida);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("PBKDF2-SHA256")]
    [InlineData("PBKDF2-SHA256:600000:AAAA")]
    [InlineData("PBKDF2-SHA256:abc:AAAA:BBBB")]
    [InlineData("PBKDF2-SHA256:0:AAAA:BBBB")]
    [InlineData("PBKDF2-SHA256:-1:AAAA:BBBB")]
    [InlineData("PBKDF2-SHA256:600000:@@@:BBBB")]
    [InlineData("PBKDF2-SHA256:600000:AAAA:@@@")]
    [InlineData("PBKDF2-SHA256:600000::")]
    [InlineData("PBKDF2-SHA256:600000:AAAA:")]
    [InlineData("OTRO:600000:AAAA:BBBB")]
    [InlineData("PBKDF2-SHA256:600000:AAAA:BBBB:CCCC")]
    public void VerificarRechazaFormatosInvalidos(string hash)
    {
        ResultadoVerificacionPassword resultado = _servicio.Verificar("ClaveSegura2026!", hash);

        Assert.False(resultado.EsValida);
    }

    [Fact]
    public void VerificarRechazaUnHashSobredimensionado()
    {
        string hash = HashDelScript + new string(':', 65_536);

        Assert.Equal(ResultadoVerificacionPassword.Incorrecta, _servicio.Verificar("PruebaRerum2026!", hash));
    }

    [Fact]
    public void VerificarRechazaBase64InvalidoDeLongitudCorrecta()
    {
        string hash = HashDelScript[..^1] + "@";

        Assert.Equal(ResultadoVerificacionPassword.Incorrecta, _servicio.Verificar("PruebaRerum2026!", hash));
    }

    [Fact]
    public void VerificarRechazaUnaContrasenaVacia()
    {
        string hash = _servicio.Generar("ClaveSegura2026!");

        Assert.False(_servicio.Verificar(string.Empty, hash).EsValida);
        Assert.False(_servicio.Verificar(null, hash).EsValida);
    }

    [Theory]
    [InlineData("corta")]
    [InlineData("12345678901")]
    [InlineData("            ")]
    public void ValidarPoliticaRechazaContrasenasInvalidas(string password)
    {
        Assert.Throws<ReglaNegocioException>(() => _servicio.ValidarPolitica(password));
    }

    [Fact]
    public void ValidarPoliticaAceptaDoceCaracteres()
    {
        string password = new('a', PoliticaPassword.LongitudMinima);

        _servicio.ValidarPolitica(password);

        Assert.Equal(PoliticaPassword.LongitudMinima, password.Length);
    }

    [Fact]
    public void GenerarRechazaUnaContrasenaCorta()
    {
        Assert.Throws<ReglaNegocioException>(() => _servicio.Generar("corta"));
    }
}
