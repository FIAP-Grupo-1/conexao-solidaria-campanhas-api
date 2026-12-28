using ConexaoSolidaria.Domain.Campanhas;
using ConexaoSolidaria.Domain.Campanhas.Excecoes;

namespace ConexaoSolidaria.UnitTests.Domain.Campanhas;

public sealed class ReceberDoacaoTests
{
    private static readonly DateTimeOffset Inicio = new(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Fim = Inicio.AddDays(30);
    private static readonly ValorDaDoacao Valor = ValorDaDoacao.Criar(150m);

    [Fact]
    public void ReceberDoacao_QuandoAceita_DevePreencherEmUtcComMilissegundos()
    {
        var campanha = Criar(StatusCampanha.Ativa);
        var doador = Guid.NewGuid();
        var agora = new DateTimeOffset(2027, 1, 15, 9, 0, 0, TimeSpan.FromHours(-3)).AddTicks(1_239_999);

        var doacao = campanha.ReceberDoacao(doador, Valor, agora);

        doacao.CampanhaId.ShouldBe(campanha.Id);
        doacao.DoadorId.ShouldBe(doador);
        doacao.Valor.ShouldBe(150m);
        doacao.Id.Version.ShouldBe(7);
        doacao.RecebidaEm.EqualsExact(new DateTimeOffset(2027, 1, 15, 12, 0, 0, 123, TimeSpan.Zero)).ShouldBeTrue();
    }

    // A fração não conta: o segundo do início e o do término ainda valem.
    [Theory]
    [InlineData(0)]
    [InlineData(9_999_999)]
    public void ReceberDoacao_QuandoNoLimiteDoPrazo_DeveAceitar(long fracao)
    {
        var campanha = Criar(StatusCampanha.Ativa);

        Should.NotThrow(() => campanha.ReceberDoacao(Guid.NewGuid(), Valor, Inicio.AddTicks(fracao)));
        Should.NotThrow(() => campanha.ReceberDoacao(Guid.NewGuid(), Valor, Fim.AddTicks(fracao)));
    }

    [Fact]
    public void ReceberDoacao_QuandoAntesDoInicio_DeveLancar() =>
        Should.Throw<CampanhaNaoIniciadaException>(
                () => Criar(StatusCampanha.Ativa).ReceberDoacao(Guid.NewGuid(), Valor, Inicio.AddTicks(-1)))
            .Message.ShouldBe("A campanha ainda não começou e não recebe doações.");

    [Fact]
    public void ReceberDoacao_QuandoDepoisDoTermino_DeveLancar() =>
        Should.Throw<CampanhaTerminadaException>(
                () => Criar(StatusCampanha.Ativa).ReceberDoacao(Guid.NewGuid(), Valor, Fim.AddSeconds(1)))
            .Message.ShouldBe("O prazo para doar a esta campanha já terminou.");

    // Fora do prazo também: o status é conferido primeiro.
    [Theory]
    [InlineData(StatusCampanha.Concluida)]
    [InlineData(StatusCampanha.Cancelada)]
    public void ReceberDoacao_QuandoNaoEstaAtiva_DeveLancar(StatusCampanha status) =>
        Should.Throw<CampanhaNaoAtivaException>(
                () => Criar(status).ReceberDoacao(Guid.NewGuid(), Valor, Fim.AddSeconds(1)))
            .Message.ShouldBe("A campanha não está ativa e não recebe doações.");

    private static Campanha Criar(StatusCampanha status) =>
        Campanha.Criar("Campanha do Agasalho", "Cobertores", Inicio, Fim, 1000m, status, Inicio.AddDays(-1));
}
