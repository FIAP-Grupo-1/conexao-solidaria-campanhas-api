using System.Globalization;
using ConexaoSolidaria.Domain.Campanhas;
using ConexaoSolidaria.Domain.Campanhas.Excecoes;
using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.UnitTests.Domain.Campanhas;

public sealed class ValorDaDoacaoTests
{
    [Theory]
    [InlineData("0.01", "0.01")]
    [InlineData("150", "150.00")]
    [InlineData("150.000", "150.00")]
    [InlineData("999999999.99", "999999999.99")]
    public void Criar_QuandoDentroDaRegra_DeveFixarDuasCasas(string informado, string esperado) =>
        ValorDaDoacao.Criar(Ler(informado)).Valor.ToString(CultureInfo.InvariantCulture).ShouldBe(esperado);

    [Theory]
    [InlineData("0")]
    [InlineData("-0.01")]
    [InlineData("0.001")]
    [InlineData("10.555")]
    [InlineData("1000000000")]
    public void Criar_QuandoForaDaRegra_DeveLancar(string informado) =>
        Should.Throw<ValorDaDoacaoInvalidoException>(() => ValorDaDoacao.Criar(Ler(informado)))
            .Message.ShouldBe("O valor da doação deve ser maior que zero, com até 2 casas decimais, e no máximo 999999999.99.");

    [Fact]
    public void Criar_QuandoAusente_DeveLancarCampoObrigatorio() =>
        Should.Throw<CampoObrigatorioException>(() => ValorDaDoacao.Criar(null))
            .Message.ShouldBe("O campo valorDoacao é obrigatório.");

    private static decimal Ler(string texto) => decimal.Parse(texto, CultureInfo.InvariantCulture);
}
