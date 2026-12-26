using ConexaoSolidaria.Application.Identidade.Abstracoes;
using ConexaoSolidaria.Domain.Identidade;
using ConexaoSolidaria.Infrastructure.Identidade.GestorInicial;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace ConexaoSolidaria.UnitTests.Infrastructure;

public sealed class GestorInicialInicializadorTests
{
    private const string Senha = "senha do gestor";
    private const string HashNovo = "hash novo";
    private const string HashGravado = "hash gravado";

    private static readonly Email EmailDoGestor = Email.Criar("gestor@example.com");
    private static readonly NomeCompleto Nome = NomeCompleto.Criar("Conta Existente");

    private static readonly Usuario Gestor =
        Usuario.CriarGestor(Nome, EmailDoGestor, HashGravado, DateTimeOffset.UnixEpoch);

    private static readonly Usuario Doador =
        Usuario.CriarDoador(Nome, EmailDoGestor, Cpf.Criar("52998224725"), HashGravado, DateTimeOffset.UnixEpoch);

    private readonly IUsuarioRepository _repositorio = Substitute.For<IUsuarioRepository>();
    private readonly IServicoDeSenha _servicoDeSenha = Substitute.For<IServicoDeSenha>();
    private readonly LogEmMemoria _log = new();
    private readonly GestorInicialInicializador _inicializador;

    public GestorInicialInicializadorTests()
    {
        _servicoDeSenha.GerarHash(Senha).Returns(HashNovo);
        _inicializador = new GestorInicialInicializador(
            _repositorio,
            _servicoDeSenha,
            TimeProvider.System,
            Options.Create(new GestorInicialOptions { GestorEmail = EmailDoGestor.Valor, GestorPassword = Senha }),
            _log);
    }

    [Fact]
    public async Task ExecutarAsync_QuandoNinguemTemOEmail_DeveCriarOGestor()
    {
        QuandoBuscarDevolver(null);
        QuandoAdicionarDevolver(true);

        await ExecutarAsync();

        await _repositorio.Received(1).TentarAdicionarAsync(
            Arg.Is<Usuario>(usuario =>
                usuario.Papel == Papel.GestorONG
                && usuario.NomeCompleto.Valor == "Gestor da ONG"
                && usuario.Email == EmailDoGestor
                && usuario.SenhaHash == HashNovo),
            Arg.Any<CancellationToken>());
        _log.Eventos.ShouldBe([(1100, LogLevel.Information)]);
    }

    [Fact]
    public async Task ExecutarAsync_QuandoOutraReplicaCriouPrimeiro_DeveTerminarSemAlterar()
    {
        QuandoBuscarDevolver(null, Gestor);
        QuandoAdicionarDevolver(false);
        _servicoDeSenha.Verificar(Senha, HashGravado).Returns(true);

        await ExecutarAsync();

        await NaoDeveTerAtualizadoSenhaAsync();
        _log.Eventos.ShouldBeEmpty();
    }

    [Fact]
    public async Task ExecutarAsync_QuandoContaSomeDepoisDoConflito_DeveLancarParaTentarDeNovo()
    {
        QuandoBuscarDevolver(null);
        QuandoAdicionarDevolver(false);

        var erro = await Should.ThrowAsync<InvalidOperationException>(ExecutarAsync);

        erro.Message.ShouldBe("O gestor inicial não foi encontrado depois do conflito de e-mail.");
    }

    [Fact]
    public async Task ExecutarAsync_QuandoEmailEDeDoador_DeveSoRegistrarErro()
    {
        QuandoBuscarDevolver(Doador);

        await ExecutarAsync();

        await NaoDeveTerAdicionadoAsync();
        await NaoDeveTerAtualizadoSenhaAsync();
        _log.Eventos.ShouldBe([(1102, LogLevel.Error)]);
    }

    [Fact]
    public async Task ExecutarAsync_QuandoSenhaConfere_NaoDeveGravarNada()
    {
        QuandoBuscarDevolver(Gestor);
        _servicoDeSenha.Verificar(Senha, HashGravado).Returns(true);

        await ExecutarAsync();

        await NaoDeveTerAdicionadoAsync();
        await NaoDeveTerAtualizadoSenhaAsync();
        _log.Eventos.ShouldBeEmpty();
    }

    [Fact]
    public async Task ExecutarAsync_QuandoSenhaNaoConfere_DeveAtualizarOHash()
    {
        QuandoBuscarDevolver(Gestor);
        _servicoDeSenha.Verificar(Senha, HashGravado).Returns(false);

        await ExecutarAsync();

        await NaoDeveTerAdicionadoAsync();
        await _repositorio.Received(1).AtualizarSenhaAsync(Gestor.Id, HashNovo, Arg.Any<CancellationToken>());
        _log.Eventos.ShouldBe([(1101, LogLevel.Information)]);
    }

    private Task ExecutarAsync() => _inicializador.ExecutarAsync(CancellationToken.None);

    private void QuandoBuscarDevolver(Usuario? primeira, Usuario? segunda = null) =>
        _repositorio.ObterPorEmailAsync(EmailDoGestor, Arg.Any<CancellationToken>()).Returns(primeira, segunda);

    private void QuandoAdicionarDevolver(bool resultado) =>
        _repositorio.TentarAdicionarAsync(Arg.Any<Usuario>(), Arg.Any<CancellationToken>()).Returns(resultado);

    private Task NaoDeveTerAdicionadoAsync() =>
        _repositorio.DidNotReceiveWithAnyArgs().TentarAdicionarAsync(default!, default);

    private Task NaoDeveTerAtualizadoSenhaAsync() =>
        _repositorio.DidNotReceiveWithAnyArgs().AtualizarSenhaAsync(default, default!, default);

    private sealed class LogEmMemoria : ILogger<GestorInicialInicializador>
    {
        public List<(int Id, LogLevel Nivel)> Eventos { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Eventos.Add((eventId.Id, logLevel));
    }
}
