using ConexaoSolidaria.Infrastructure.Campanhas.Mensageria;

namespace ConexaoSolidaria.UnitTests.Application.Campanhas;

public sealed class ContratoPublicadoTests
{
    [Fact]
    public void Contrato_QuandoPublicado_DeveConterJsonIdenticoAoArquivoDeExemplo() =>
        LerDocumento("contrato-doacao-recebida.md")
            .ShouldContain($"```json\n{LerDocumento("exemplos/doacao-recebida.json").Trim()}\n```");

    [Theory]
    [InlineData(TopologiaDoacoes.Exchange)]
    [InlineData(TopologiaDoacoes.ExchangeDlx)]
    [InlineData(TopologiaDoacoes.Fila)]
    [InlineData(TopologiaDoacoes.FilaDlq)]
    [InlineData(TopologiaDoacoes.RoutingKey)]
    [InlineData("x-queue-type")]
    [InlineData("x-delivery-limit")]
    [InlineData("x-dead-letter-exchange")]
    [InlineData("x-dead-letter-routing-key")]
    public void Contrato_QuandoPublicado_DeveCitarCadaNomeDaTopologia(string nome) =>
        LerDocumento("contrato-doacao-recebida.md").ShouldContain($"`{nome}`");

    private static string LerDocumento(string caminho) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "docs", caminho)).ReplaceLineEndings("\n");
}
