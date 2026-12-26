using ConexaoSolidaria.Application.Identidade.Abstracoes;
using ConexaoSolidaria.Application.Identidade.CadastrarDoador;
using ConexaoSolidaria.Domain.Identidade;
using ConexaoSolidaria.Domain.Identidade.Excecoes;
using NSubstitute;

namespace ConexaoSolidaria.UnitTests.Application.Identidade;

public sealed class CadastrarDoadorUseCaseTests
{
    private const string Senha = "senha de teste";
    private const string Hash = "hash gerado";

    private static readonly CadastrarDoadorRequest Valida =
        new(" Maria Exemplo ", "Maria@Example.com", "529.982.247-25", Senha);

    private readonly IUsuarioRepository _repositorio = Substitute.For<IUsuarioRepository>();
    private readonly IServicoDeSenha _servicoDeSenha = Substitute.For<IServicoDeSenha>();
    private readonly CadastrarDoadorUseCase _casoDeUso;

    public CadastrarDoadorUseCaseTests()
    {
        _servicoDeSenha.GerarHash(Senha).Returns(Hash);
        _repositorio.TentarAdicionarAsync(Arg.Any<Usuario>(), Arg.Any<CancellationToken>()).Returns(true);
        _casoDeUso = new CadastrarDoadorUseCase(_repositorio, _servicoDeSenha, TimeProvider.System);
    }

    // Cada linha estraga também os campos seguintes: prova a ordem nome, e-mail, CPF, senha.
    public static TheoryData<CadastrarDoadorRequest, Type> Invalidas => new()
    {
        { new(null, null, null, null), typeof(NomeCompletoInvalidoException) },
        { Valida with { Email = "invalido", Cpf = null, Senha = null }, typeof(EmailInvalidoException) },
        { Valida with { Cpf = "123", Senha = null }, typeof(CpfInvalidoException) },
        { Valida with { Senha = "curta" }, typeof(SenhaInvalidaException) },
    };

    [Fact]
    public async Task ExecuteAsync_QuandoDadosValidos_DeveGravarDoadorComHashEDevolverDadosNormalizados()
    {
        Usuario? gravado = null;
        await _repositorio.TentarAdicionarAsync(Arg.Do<Usuario>(usuario => gravado = usuario), Arg.Any<CancellationToken>());

        var resposta = await _casoDeUso.ExecuteAsync(Valida, CancellationToken.None);

        gravado.ShouldNotBeNull();
        gravado.SenhaHash.ShouldBe(Hash);
        gravado.Papel.ShouldBe(Papel.Doador);
        gravado.Cpf!.Valor.ShouldBe("52998224725");
        resposta.ShouldBe(new CadastrarDoadorResponse(gravado.Id, "Maria Exemplo", "maria@example.com", Papel.Doador));
    }

    [Fact]
    public async Task ExecuteAsync_QuandoEmailJaExiste_DeveLancarConflitoSemCitarOEmail()
    {
        _repositorio.TentarAdicionarAsync(Arg.Any<Usuario>(), Arg.Any<CancellationToken>()).Returns(false);

        var erro = await Should.ThrowAsync<EmailJaCadastradoException>(
            () => _casoDeUso.ExecuteAsync(Valida, CancellationToken.None));

        erro.Message.ShouldBe("Já existe um cadastro com este e-mail.");
    }

    [Theory]
    [MemberData(nameof(Invalidas))]
    public async Task ExecuteAsync_QuandoCampoInvalido_DeveLancarSemGerarHashNemGravar(
        CadastrarDoadorRequest request, Type esperada)
    {
        var erro = await Should.ThrowAsync<Exception>(() => _casoDeUso.ExecuteAsync(request, CancellationToken.None));

        erro.ShouldBeOfType(esperada);
        _servicoDeSenha.DidNotReceiveWithAnyArgs().GerarHash(default!);
        await _repositorio.DidNotReceiveWithAnyArgs().TentarAdicionarAsync(default!, default);
    }
}
