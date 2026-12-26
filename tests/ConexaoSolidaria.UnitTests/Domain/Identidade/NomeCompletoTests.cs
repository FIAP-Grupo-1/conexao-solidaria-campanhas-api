using ConexaoSolidaria.Domain.Identidade;
using ConexaoSolidaria.Domain.Identidade.Excecoes;

namespace ConexaoSolidaria.UnitTests.Domain.Identidade;

public sealed class NomeCompletoTests
{
    public static TheoryData<string?> Invalidos => new()
    {
        null, "", "   ", "ab", "  ab  ", new string('a', 151), "abc\0def", "abc\ndef",
    };

    [Fact]
    public void Criar_QuandoHaEspacosNasPontas_DeveRemover() =>
        NomeCompleto.Criar("  Maria Exemplo ").Valor.ShouldBe("Maria Exemplo");

    [Theory]
    [InlineData(3)]
    [InlineData(150)]
    public void Criar_QuandoTamanhoNoLimite_DeveAceitar(int tamanho) =>
        NomeCompleto.Criar(new string('a', tamanho)).Valor.Length.ShouldBe(tamanho);

    [Theory]
    [MemberData(nameof(Invalidos))]
    public void Criar_QuandoForaDaRegra_DeveLancar(string? valor) =>
        Should.Throw<NomeCompletoInvalidoException>(() => NomeCompleto.Criar(valor))
            .Message.ShouldBe("O nome completo deve ter de 3 a 150 caracteres, sem caracteres de controle.");

    [Fact]
    public void DoBanco_QuandoValorLido_DeveManterSemValidar() => NomeCompleto.DoBanco("x").Valor.ShouldBe("x");
}
