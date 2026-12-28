using System.Diagnostics;
using System.Text.Json;
using ConexaoSolidaria.API.Configuration;

namespace ConexaoSolidaria.UnitTests.API;

public sealed class DataComFusoConverterTests
{
    private static readonly JsonSerializerOptions Opcoes = new() { Converters = { new DataComFusoConverter() } };

    // Cada T era um novo ponto de partida da regex: com 100 mil, o custo quadrático passa de um minuto.
    // O limite é folgado de propósito: o custo linear leva milissegundos.
    [Fact]
    public void Ler_QuandoTextoLongoCheioDeT_DeveRecusarEmTempoLinear()
    {
        var json = $"\"{new string('T', 100_000)}\"";
        var cronometro = Stopwatch.StartNew();

        Should.Throw<DataSemFusoException>(() => JsonSerializer.Deserialize<DateTimeOffset>(json, Opcoes));

        cronometro.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(10));
    }
}
