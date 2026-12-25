using System.Text;
using System.Text.Json;
using ConexaoSolidaria.Application.Campanhas.Eventos;

namespace ConexaoSolidaria.UnitTests.Application.Campanhas;

public sealed class DoacaoRecebidaSerializerTests
{
    private static readonly DoacaoRecebidaEvent Evento = new(
        Guid.Parse("0b9f6c1e-6a0e-4c56-9d0b-3f6f6b1f2a11"),
        Guid.Parse("7f1f3f0a-2c55-4c0e-8e0e-5b8f1f0c9d22"),
        Guid.Parse("c2a7f6de-91b4-4a3b-bb1e-1d2f3a4b5c33"),
        Guid.Parse("e4d3c2b1-0f9e-4d8c-a7b6-958473625144"),
        150m,
        new DateTimeOffset(2027, 1, 10, 14, 30, 0, TimeSpan.Zero));

    [Fact]
    public void Serializar_QuandoEventoDoExemplo_DeveGerarMesmosCamposDoJsonPublicado()
    {
        var publicado = LerExemplo();

        var gerado = DoacaoRecebidaSerializer.Serializar(Evento);

        // Nome, ordem e texto bruto: 150 e 150.00 são diferentes aqui.
        LerCampos(gerado).ShouldBe(LerCampos(publicado));
    }

    [Fact]
    public void Serializar_QuandoChamado_DeveGerarUtf8SemBomESemIndentacao()
    {
        var texto = Encoding.UTF8.GetString(DoacaoRecebidaSerializer.Serializar(Evento));

        texto.ShouldStartWith("{\"eventId\":");
        texto.ShouldNotContain("\n");
    }

    [Theory]
    [InlineData("150", "150.00")]
    [InlineData("0.01", "0.01")]
    [InlineData("10.5", "10.50")]
    [InlineData("1.0000", "1.00")]
    public void Serializar_QuandoValorTemAteDuasCasasSignificativas_DeveEscreverExatamenteDuas(
        string valor, string esperado)
    {
        var evento = Evento with { Valor = decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture) };

        LerCampos(DoacaoRecebidaSerializer.Serializar(evento)).ShouldContain($"valor={esperado}");
    }

    [Fact]
    public void Serializar_QuandoValorTemTresCasas_DeveLancarJsonException()
    {
        var erro = Should.Throw<JsonException>(() => DoacaoRecebidaSerializer.Serializar(Evento with { Valor = 1.001m }));

        erro.Message.ShouldBe("O valor da doação deve ter no máximo 2 casas decimais.");
    }

    [Fact]
    public void Serializar_QuandoHorarioTemOutroFuso_DeveConverterParaUtcComZ()
    {
        var evento = Evento with { OcorridoEm = new DateTimeOffset(2027, 1, 10, 11, 30, 0, TimeSpan.FromHours(-3)) };

        LerCampos(DoacaoRecebidaSerializer.Serializar(evento)).ShouldContain("ocorridoEm=\"2027-01-10T14:30:00.000Z\"");
    }

    [Fact]
    public void Desserializar_QuandoJsonPublicado_DeveDevolverEventoEquivalente() =>
        DoacaoRecebidaSerializer.Desserializar(LerExemplo()).ShouldBe(Evento);

    [Fact]
    public void Desserializar_QuandoHaCampoDesconhecido_DeveIgnorar()
    {
        var json = Encoding.UTF8.GetString(LerExemplo()).Replace("{", "{ \"campoNovo\": 1,");

        DoacaoRecebidaSerializer.Desserializar(Encoding.UTF8.GetBytes(json)).ShouldBe(Evento);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"eventId\":\"0b9f6c1e-6a0e-4c56-9d0b-3f6f6b1f2a11\",\"valor\":150.00}")]
    public void Desserializar_QuandoCorpoNuloOuCampoAusente_DeveLancarJsonException(string json) =>
        Should.Throw<JsonException>(() => DoacaoRecebidaSerializer.Desserializar(Encoding.UTF8.GetBytes(json)));

    private static byte[] LerExemplo() =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "docs", "exemplos", "doacao-recebida.json"));

    private static string[] LerCampos(byte[] json)
    {
        using var documento = JsonDocument.Parse(json);
        return [.. documento.RootElement.EnumerateObject().Select(campo => $"{campo.Name}={campo.Value.GetRawText()}")];
    }
}
