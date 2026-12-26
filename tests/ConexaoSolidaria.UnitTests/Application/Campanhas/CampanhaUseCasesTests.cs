using ConexaoSolidaria.Application.Campanhas;
using ConexaoSolidaria.Application.Campanhas.CriarCampanha;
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

    private sealed class RelogioFixo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Agora;
    }
}
