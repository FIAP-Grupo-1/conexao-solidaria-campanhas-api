using ConexaoSolidaria.Application.Compartilhado;

namespace ConexaoSolidaria.UnitTests.Application.Compartilhado;

public sealed class PaginacaoTests
{
    [Theory]
    [InlineData(null, null, 1, 20, 0)]
    [InlineData(3, 10, 3, 10, 20)]
    [InlineData(1, 1, 1, 1, 0)]
    [InlineData(1_000_000, 100, 1_000_000, 100, 99_999_900)]
    public void Criar_QuandoAusenteOuNoLimite_DeveAceitarECalcularQuantosPular(
        int? pagina, int? tamanho, int paginaEsperada, int tamanhoEsperado, int pular)
    {
        var paginacao = Paginacao.Criar(pagina, tamanho);

        paginacao.Pagina.ShouldBe(paginaEsperada);
        paginacao.TamanhoPagina.ShouldBe(tamanhoEsperado);
        paginacao.Pular.ShouldBe(pular);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1_000_001, 20)]
    [InlineData(1, 0)]
    [InlineData(1, -1)]
    [InlineData(1, 101)]
    public void Criar_QuandoForaDosLimites_DeveLancar(int pagina, int tamanho) =>
        Should.Throw<PaginacaoInvalidaException>(() => Paginacao.Criar(pagina, tamanho))
            .Message.ShouldBe("A pagina deve ser de 1 a 1000000 e o tamanhoPagina, de 1 a 100.");
}
