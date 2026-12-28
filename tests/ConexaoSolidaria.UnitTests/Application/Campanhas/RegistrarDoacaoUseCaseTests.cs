using System.Text;
using ConexaoSolidaria.Application.Campanhas.Eventos;
using ConexaoSolidaria.Application.Campanhas.RegistrarDoacao;
using ConexaoSolidaria.Domain.Campanhas;
using ConexaoSolidaria.Domain.Campanhas.Excecoes;
using ConexaoSolidaria.Domain.Compartilhado.Excecoes;

namespace ConexaoSolidaria.UnitTests.Application.Campanhas;

public sealed class RegistrarDoacaoUseCaseTests
{
    private static readonly DateTimeOffset Fim = new(2027, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private readonly RelogioManual _relogio = new() { Agora = Fim };
    private readonly Campanha _campanha = Campanha.Criar(
        "Campanha do Agasalho", "Cobertores", Fim.AddDays(-5), Fim, 1000m, StatusCampanha.Ativa, Fim.AddDays(-5));

    [Fact]
    public async Task Executar_QuandoAceita_DeveGravarComOsDadosDaRequisicao()
    {
        var gravador = new GravadorFalso(_campanha);
        var doador = Guid.NewGuid();

        var resposta = await Executar(gravador, new(_campanha.Id, 150m), doador);

        gravador.CampanhaId.ShouldBe(_campanha.Id);
        gravador.CorrelationId.ShouldBe("correlacao");
        gravador.Gravada.ShouldNotBeNull().DoadorId.ShouldBe(doador);
        resposta.ShouldBe(new DoacaoResponse(gravador.Gravada.Id, _campanha.Id, 150m, Fim));
    }

    // O término passa enquanto a doação espera o bloqueio: vale a hora de depois da espera.
    [Fact]
    public async Task Executar_QuandoOTerminoPassaDuranteAEspera_DeveRecusar()
    {
        var gravador = new GravadorFalso(_campanha, aoBloquear: () => _relogio.Agora = Fim.AddSeconds(1));

        await Should.ThrowAsync<CampanhaTerminadaException>(() => Executar(gravador, new(_campanha.Id, 150m)));

        gravador.Gravada.ShouldBeNull();
    }

    [Fact]
    public Task Executar_QuandoCampanhaNaoExiste_DeveLancarNaoEncontrada() =>
        Should.ThrowAsync<CampanhaNaoEncontradaException>(
            () => Executar(new GravadorFalso(campanha: null), new(Guid.NewGuid(), 150m)));

    [Fact]
    public async Task Executar_QuandoCorpoInvalido_DeveLancarSemAbrirTransacao()
    {
        var gravador = new GravadorFalso(_campanha);

        (await Should.ThrowAsync<CampoObrigatorioException>(() => Executar(gravador, new(null, 0m))))
            .Message.ShouldBe("O campo idCampanha é obrigatório.");
        await Should.ThrowAsync<ValorDaDoacaoInvalidoException>(() => Executar(gravador, new(_campanha.Id, 0m)));

        gravador.CampanhaId.ShouldBeNull();
    }

    [Fact]
    public void De_QuandoDoacaoAceita_DeveGerarOEventoDoContrato()
    {
        var doacao = _campanha.ReceberDoacao(Guid.NewGuid(), ValorDaDoacao.Criar(10.5m), Fim.AddMilliseconds(7));

        var evento = DoacaoRecebidaEvent.De(doacao);

        evento.EventId.Version.ShouldBe(7);
        evento.EventId.ShouldNotBe(doacao.Id);
        Encoding.UTF8.GetString(DoacaoRecebidaSerializer.Serializar(evento)).ShouldBe(
            $$"""{"eventId":"{{evento.EventId}}","doacaoId":"{{doacao.Id}}","campanhaId":"{{_campanha.Id}}","""
            + $$""" "doadorId":"{{doacao.DoadorId}}","valor":10.50,"ocorridoEm":"2027-01-15T12:00:00.007Z"}""".TrimStart());
    }

    private Task<DoacaoResponse> Executar(
        GravadorFalso gravador, RegistrarDoacaoRequest request, Guid? doador = null) =>
        new RegistrarDoacaoUseCase(gravador, _relogio)
            .ExecuteAsync(request, doador ?? Guid.NewGuid(), "correlacao", CancellationToken.None);

    private sealed class GravadorFalso(Campanha? campanha, Action? aoBloquear = null) : IGravadorDeDoacoes
    {
        public Guid? CampanhaId { get; private set; }
        public string? CorrelationId { get; private set; }
        public Doacao? Gravada { get; private set; }

        public Task<Doacao> GravarAsync(
            Guid campanhaId, Func<Campanha?, Doacao> receber, string correlationId, CancellationToken ct)
        {
            CampanhaId = campanhaId;
            CorrelationId = correlationId;
            aoBloquear?.Invoke();
            Gravada = receber(campanha);
            return Task.FromResult(Gravada);
        }
    }

    private sealed class RelogioManual : TimeProvider
    {
        public DateTimeOffset Agora { get; set; }

        public override DateTimeOffset GetUtcNow() => Agora;
    }
}
