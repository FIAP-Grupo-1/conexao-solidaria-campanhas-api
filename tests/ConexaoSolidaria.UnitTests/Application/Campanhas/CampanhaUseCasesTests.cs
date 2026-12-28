using ConexaoSolidaria.Application.Campanhas;
using ConexaoSolidaria.Application.Campanhas.CriarCampanha;
using ConexaoSolidaria.Application.Campanhas.EditarCampanha;
using ConexaoSolidaria.Application.Campanhas.ListarCampanhas;
using ConexaoSolidaria.Application.Campanhas.ListarPainel;
using ConexaoSolidaria.Application.Campanhas.ObterCampanha;
using ConexaoSolidaria.Application.Compartilhado;
using ConexaoSolidaria.Domain.Campanhas;
using ConexaoSolidaria.Domain.Campanhas.Excecoes;
using NSubstitute;

namespace ConexaoSolidaria.UnitTests.Application.Campanhas;

public sealed class CampanhaUseCasesTests
{
    private static readonly DateTimeOffset Agora = new(2027, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private static readonly SalvarCampanhaRequest Valida = new(
        " Campanha do Agasalho ", " Cobertores ", Agora.AddDays(-5), Agora.AddDays(30), 15000m, StatusCampanha.Ativa);

    private readonly ICampanhaRepository _repositorio = Substitute.For<ICampanhaRepository>();
    private readonly IConsultaDeCampanhas _consulta = Substitute.For<IConsultaDeCampanhas>();
    private readonly RelogioFixo _relogio = new();

    [Fact]
    public async Task Criar_QuandoValida_DeveGravarEDevolverNormalizada()
    {
        Campanha? gravada = null;
        await _repositorio.AdicionarAsync(Arg.Do<Campanha>(campanha => gravada = campanha), Arg.Any<CancellationToken>());

        var resposta = await new CriarCampanhaUseCase(_repositorio, _relogio).ExecuteAsync(Valida, CancellationToken.None);

        gravada.ShouldNotBeNull();
        gravada.CriadoEm.ShouldBe(Agora);
        resposta.ShouldBe(new CampanhaResponse(
            gravada.Id,
            "Campanha do Agasalho",
            "Cobertores",
            Agora.AddDays(-5),
            Agora.AddDays(30),
            15000m,
            StatusCampanha.Ativa));
    }

    [Fact]
    public async Task Criar_QuandoInvalida_NaoDeveGravar()
    {
        await Should.ThrowAsync<TituloInvalidoException>(() => new CriarCampanhaUseCase(_repositorio, _relogio)
            .ExecuteAsync(Valida with { Titulo = null }, CancellationToken.None));

        await _repositorio.DidNotReceiveWithAnyArgs().AdicionarAsync(default!, default);
    }

    [Fact]
    public async Task Editar_QuandoValida_DeveAtualizarUmaVezAMesmaCampanha()
    {
        var campanha = Guardar();

        var resposta = await Editar(campanha.Id, Valida with { Titulo = "Outro título", Status = StatusCampanha.Concluida });

        resposta.ShouldBe(CampanhaResponse.De(campanha));
        resposta.Titulo.ShouldBe("Outro título");
        resposta.Status.ShouldBe(StatusCampanha.Concluida);
        await _repositorio.ReceivedWithAnyArgs(1).AtualizarAsync(default!, default);
        await _repositorio.Received(1).AtualizarAsync(campanha, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Editar_QuandoNaoExisteECorpoInvalido_DeveLancarNaoEncontrada()
    {
        var erro = await Should.ThrowAsync<CampanhaNaoEncontradaException>(
            () => Editar(Guid.NewGuid(), new(null, null, null, null, null, null)));

        erro.Message.ShouldBe("Campanha não encontrada.");
    }

    [Fact]
    public async Task Editar_QuandoInvalida_NaoDeveGravar()
    {
        var campanha = Guardar();

        await Should.ThrowAsync<TituloInvalidoException>(() => Editar(campanha.Id, Valida with { Titulo = null }));

        await _repositorio.DidNotReceiveWithAnyArgs().AtualizarAsync(default!, default);
    }

    [Fact]
    public async Task Obter_QuandoExiste_DeveDevolver()
    {
        var campanha = Guardar();

        var resposta = await new ObterCampanhaUseCase(_repositorio).ExecuteAsync(campanha.Id, CancellationToken.None);

        resposta.ShouldBe(CampanhaResponse.De(campanha));
    }

    [Fact]
    public Task Obter_QuandoNaoExiste_DeveLancarNaoEncontrada() =>
        Should.ThrowAsync<CampanhaNaoEncontradaException>(
            () => new ObterCampanhaUseCase(_repositorio).ExecuteAsync(Guid.NewGuid(), CancellationToken.None));

    [Fact]
    public async Task Listas_QuandoPaginacaoValida_DevemRepassarEDevolverAResposta()
    {
        var campanhas = new PaginaResponse<CampanhaResponse>([], 3, 10, 0);
        var painel = new PaginaResponse<CampanhaDoPainelResponse>([], 3, 10, 0);
        _consulta.ListarAsync(Paginacao.Criar(3, 10), Arg.Any<CancellationToken>()).Returns(campanhas);
        _consulta.ListarPainelAsync(Paginacao.Criar(3, 10), Arg.Any<CancellationToken>()).Returns(painel);

        (await new ListarCampanhasUseCase(_consulta).ExecuteAsync(3, 10, CancellationToken.None)).ShouldBeSameAs(campanhas);
        (await new ListarPainelUseCase(_consulta).ExecuteAsync(3, 10, CancellationToken.None)).ShouldBeSameAs(painel);
    }

    [Fact]
    public async Task Listas_QuandoPaginacaoInvalida_DevemLancarSemConsultar()
    {
        await Should.ThrowAsync<PaginacaoInvalidaException>(
            () => new ListarCampanhasUseCase(_consulta).ExecuteAsync(0, 10, CancellationToken.None));
        await Should.ThrowAsync<PaginacaoInvalidaException>(
            () => new ListarPainelUseCase(_consulta).ExecuteAsync(1, 101, CancellationToken.None));

        _consulta.ReceivedCalls().ShouldBeEmpty();
    }

    private Task<CampanhaResponse> Editar(Guid id, SalvarCampanhaRequest request) =>
        new EditarCampanhaUseCase(_repositorio, _relogio).ExecuteAsync(id, request, CancellationToken.None);

    private Campanha Guardar()
    {
        var campanha = Campanha.Criar(
            "Campanha guardada", "x", Agora.AddDays(-5), Agora.AddDays(30), 1000m, StatusCampanha.Ativa, Agora);
        _repositorio.ObterPorIdAsync(campanha.Id, Arg.Any<CancellationToken>()).Returns(campanha);
        return campanha;
    }

    private sealed class RelogioFixo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Agora;
    }
}
