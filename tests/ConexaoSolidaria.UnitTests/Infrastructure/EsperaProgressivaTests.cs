using ConexaoSolidaria.Infrastructure.Compartilhado;

namespace ConexaoSolidaria.UnitTests.Infrastructure;

public sealed class EsperaProgressivaTests
{
    [Theory]
    [InlineData(3, 30, new[] { 3, 6, 12, 24, 30, 30 })]
    [InlineData(5, 30, new[] { 5, 10, 20, 30, 30 })]
    public void Proxima_QuandoChamadaEmSequencia_DeveDobrarAteOMaximo(int inicial, int maxima, int[] esperadas)
    {
        var espera = new EsperaProgressiva(TimeSpan.FromSeconds(inicial), TimeSpan.FromSeconds(maxima));

        var obtidas = esperadas.Select(_ => (int)espera.Proxima().TotalSeconds).ToArray();

        obtidas.ShouldBe(esperadas);
    }

    [Fact]
    public void Reiniciar_QuandoJaHouveTentativas_DeveVoltarAEsperaInicial()
    {
        var espera = new EsperaProgressiva(TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(30));
        espera.Proxima();
        espera.Proxima();

        espera.Reiniciar();

        espera.Proxima().ShouldBe(TimeSpan.FromSeconds(3));
        espera.Proxima().ShouldBe(TimeSpan.FromSeconds(6));
    }
}
