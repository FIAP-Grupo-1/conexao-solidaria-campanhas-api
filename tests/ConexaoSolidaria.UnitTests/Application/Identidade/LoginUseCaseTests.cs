using ConexaoSolidaria.Application.Identidade.Abstracoes;
using ConexaoSolidaria.Application.Identidade.Login;
using ConexaoSolidaria.Domain.Compartilhado.Excecoes;
using ConexaoSolidaria.Domain.Identidade;
using ConexaoSolidaria.Domain.Identidade.Excecoes;
using NSubstitute;

namespace ConexaoSolidaria.UnitTests.Application.Identidade;

public sealed class LoginUseCaseTests
{
    private const string Senha = "senha de teste";
    private const string Hash = "hash gravado";

    private static readonly Email EmailDaConta = Email.Criar("maria@example.com");

    private static readonly Usuario Conta = Usuario.CriarDoador(
        NomeCompleto.Criar("Maria Exemplo"), EmailDaConta, Cpf.Criar("52998224725"), Hash, DateTimeOffset.UnixEpoch);

    private readonly IUsuarioRepository _repositorio = Substitute.For<IUsuarioRepository>();
    private readonly IServicoDeSenha _servicoDeSenha = Substitute.For<IServicoDeSenha>();
    private readonly IEmissorDeToken _emissorDeToken = Substitute.For<IEmissorDeToken>();
    private readonly LoginUseCase _casoDeUso;

    public LoginUseCaseTests()
    {
        _repositorio.ObterPorEmailAsync(EmailDaConta, Arg.Any<CancellationToken>()).Returns(Conta);
        _emissorDeToken.Emitir(Conta).Returns(new TokenDeAcesso("token emitido", 3600));
        _casoDeUso = new LoginUseCase(_repositorio, _servicoDeSenha, _emissorDeToken);
    }

    [Fact]
    public async Task ExecuteAsync_QuandoCredenciaisCertas_DeveDevolverToken()
    {
        _servicoDeSenha.Verificar(Senha, Hash).Returns(true);

        var resposta = await ExecutarAsync("Maria@Example.com", Senha);

        resposta.ShouldBe(new LoginResponse("token emitido", "Bearer", 3600));
        DeveTerVerificadoUmaVez(Senha, Hash);
    }

    [Fact]
    public async Task ExecuteAsync_QuandoSenhaErrada_DeveRecusarDepoisDeUmaVerificacaoComOHashReal()
    {
        await DeveRecusarAsync(EmailDaConta.Valor, "outra senha");

        DeveTerVerificadoUmaVez("outra senha", Hash);
    }

    // Verificar devolve true de propósito: sem usuário, o resultado dela não pode liberar o login.
    [Fact]
    public async Task ExecuteAsync_QuandoUsuarioNaoExiste_DeveRecusarDepoisDeUmaVerificacaoSemHash()
    {
        _servicoDeSenha.Verificar(Senha, null).Returns(true);

        await DeveRecusarAsync("ninguem@example.com", Senha);

        DeveTerVerificadoUmaVez(Senha, null);
    }

    [Fact]
    public async Task ExecuteAsync_QuandoEmailMalformado_DeveRecusarSemConsultarORepositorio()
    {
        await DeveRecusarAsync("malformado", Senha);

        DeveTerVerificadoUmaVez(Senha, null);
        await _repositorio.DidNotReceiveWithAnyArgs().ObterPorEmailAsync(default!, default);
    }

    [Fact]
    public async Task ExecuteAsync_QuandoSenhaPassaDe72Bytes_DeveRecusarSemConsultarORepositorio()
    {
        var senha = new string('a', 73);

        await DeveRecusarAsync(EmailDaConta.Valor, senha);

        DeveTerVerificadoUmaVez(senha, null);
        await _repositorio.DidNotReceiveWithAnyArgs().ObterPorEmailAsync(default!, default);
    }

    [Fact]
    public async Task ExecuteAsync_QuandoSenhaSoTemEspacos_DeveRecusarComoCredencialInvalida()
    {
        await DeveRecusarAsync(EmailDaConta.Valor, "   ");

        DeveTerVerificadoUmaVez("   ", Hash);
    }

    [Theory]
    [InlineData(null, Senha, "email")]
    [InlineData("   ", Senha, "email")]
    [InlineData("maria@example.com", null, "senha")]
    [InlineData("maria@example.com", "", "senha")]
    public async Task ExecuteAsync_QuandoFaltaCampo_DeveLancarSemVerificarSenha(string? email, string? senha, string campo)
    {
        var erro = await Should.ThrowAsync<CampoObrigatorioException>(() => ExecutarAsync(email, senha));

        erro.Message.ShouldBe($"O campo {campo} é obrigatório.");
        _servicoDeSenha.DidNotReceiveWithAnyArgs().Verificar(default!, default);
    }

    private Task<LoginResponse> ExecutarAsync(string? email, string? senha) =>
        _casoDeUso.ExecuteAsync(new LoginRequest(email, senha), CancellationToken.None);

    private async Task DeveRecusarAsync(string email, string senha)
    {
        var erro = await Should.ThrowAsync<CredenciaisInvalidasException>(() => ExecutarAsync(email, senha));

        erro.Message.ShouldBe("E-mail ou senha inválidos.");
        _emissorDeToken.DidNotReceiveWithAnyArgs().Emitir(default!);
    }

    private void DeveTerVerificadoUmaVez(string senha, string? hash)
    {
        _servicoDeSenha.ReceivedWithAnyArgs(1).Verificar(default!, default);
        _servicoDeSenha.Received(1).Verificar(senha, hash);
    }
}
