using Rerum.Contracts.Respaldos;
using Rerum.Desktop.ViewModels;

namespace Rerum.UnitTests.Operaciones;

public sealed class RespaldosPresentacionTests
{
    [Theory]
    [InlineData("respaldo001-01-12-2026-10-00.dump", true, true, "PostgreSQL", "Comprobación de catálogo registrada")]
    [InlineData("respaldo002-01-12-2026-10-00.zip", true, true, "Integral", "Integridad comprobada al registrar o verificar")]
    [InlineData("respaldo003-01-12-2026-10-00.zip", false, true, "Integral", "Faltante o ruta inválida")]
    public void DistingueTipoDisponibilidadYComprobacion(
        string nombre, bool disponible, bool verificado, string tipo, string estado)
    {
        var fila = RespaldosViewModel.FilaRespaldo.Desde(new RespaldoDto
        {
            NombreArchivo = nombre,
            FechaHora = DateTimeOffset.UnixEpoch,
            Disponible = disponible,
            Verificado = verificado
        });

        Assert.Equal(tipo, fila.Tipo);
        Assert.Equal(estado, fila.Estado);
    }
}
