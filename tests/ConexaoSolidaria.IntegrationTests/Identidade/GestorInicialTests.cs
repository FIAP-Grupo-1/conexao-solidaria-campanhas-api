using ConexaoSolidaria.Application.Identidade.Abstracoes;
using ConexaoSolidaria.Domain.Identidade;
using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using ConexaoSolidaria.Infrastructure.DependencyInjection;
using ConexaoSolidaria.IntegrationTests.Infra;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Serilog;
using Serilog.Events;

namespace ConexaoSolidaria.IntegrationTests.Identidade;

/// <summary>Cada teste usa um banco vazio próprio e réplicas sem API: só o registro real da Infrastructure.</summary>
[Collection(ApiCollection.Nome)]
public sealed class GestorInicialTests(ApiFixture api)
{
    private const string Senha = "senha inicial";

    [Fact]
    public async Task ExecuteAsync_QuandoDuasReplicasSobemEmBancoVazio_DeveCriarUmGestorSo()
    {
        var banco = await api.CriarBancoVazioAsync();
        await using var replicaA = new Replica(banco, Senha);
        await using var replicaB = new Replica(banco, Senha);

        await Task.WhenAll(replicaA.ExecutarAsync(), replicaB.ExecutarAsync());

        (await ContarAsync(banco, "identidade.usuarios WHERE papel = 'GestorONG'")).ShouldBe(1L);
        (await ContarAsync(banco, "public.\"__EFMigrationsHistory\"")).ShouldBe(2L);
        replicaA.Eventos(1100).Concat(replicaB.Eventos(1100)).Count().ShouldBe(1);
    }

    [Fact]
    public async Task ExecuteAsync_QuandoReiniciaComAMesmaSenha_NaoDeveMudarALinha()
    {
        var banco = await api.CriarBancoVazioAsync();
        await SubirAsync(banco, Senha);
        var antes = await LerLinhaAsync(banco, ConfiguracaoDeTeste.GestorEmail);

        await SubirAsync(banco, Senha);

        (await LerLinhaAsync(banco, ConfiguracaoDeTeste.GestorEmail)).ShouldBe(antes);
        (await ContarAsync(banco, "identidade.usuarios")).ShouldBe(1L);
    }

    [Fact]
    public async Task ExecuteAsync_QuandoReiniciaComOutraSenha_DeveAtualizarSoOHash()
    {
        const string novaSenha = "senha trocada";
        var banco = await api.CriarBancoVazioAsync();
        await SubirAsync(banco, Senha);
        await using var replica = new Replica(banco, novaSenha);
        var antes = await replica.ObterGestorAsync();

        await replica.ExecutarAsync();

        var depois = await replica.ObterGestorAsync();
        depois.Id.ShouldBe(antes.Id);
        depois.SenhaHash.ShouldNotBe(antes.SenhaHash);
        replica.SenhaConfere(novaSenha, depois.SenhaHash).ShouldBeTrue();
        replica.SenhaConfere(Senha, depois.SenhaHash).ShouldBeFalse();
        replica.Eventos(1101).Count().ShouldBe(1);
    }

    [Fact]
    public async Task ExecuteAsync_QuandoEmailEDeDoador_DeveManterAContaEFicarPronta()
    {
        const string emailDoDoador = "doador@example.com";
        var banco = await api.CriarBancoVazioAsync();
        await SubirAsync(banco, Senha);
        await using var replica = new Replica(banco, Senha, emailDoDoador);
        await replica.AdicionarDoadorAsync(emailDoDoador);
        var antes = await LerLinhaAsync(banco, emailDoDoador);

        await replica.ExecutarAsync();

        (await LerLinhaAsync(banco, emailDoDoador)).ShouldBe(antes);
        var log = replica.Eventos(1102).Single();
        log.Level.ShouldBe(LogEventLevel.Error);
        log.RenderMessage().ShouldNotContain(emailDoDoador);
        log.Properties.Values.ShouldAllBe(valor => !valor.ToString().Contains(emailDoDoador));
    }

    // Registrado depois do gestor inicial: se a API ficar pronta antes da hora, este inicializador enxerga.
    [Fact]
    public async Task ExecuteAsync_EnquantoOsDadosIniciaisNaoTerminam_NaoDeveFicarPronta()
    {
        var banco = await api.CriarBancoVazioAsync();
        var sonda = new SondaDeProntidao();
        await using var replica = new Replica(banco, Senha, registrar: services => services
            .AddSingleton<IInicializadorDeDados>(provedor =>
            {
                sonda.Estado = provedor.GetRequiredService<EstadoMigracoes>();
                return sonda;
            }));

        await replica.ExecutarAsync();

        sonda.ProntaDuranteAExecucao.ShouldBe([false]);
    }

    private sealed class SondaDeProntidao : IInicializadorDeDados
    {
        public EstadoMigracoes? Estado { get; set; }

        public List<bool> ProntaDuranteAExecucao { get; } = [];

        public Task ExecutarAsync(CancellationToken cancellationToken)
        {
            ProntaDuranteAExecucao.Add(Estado!.Concluidas);
            return Task.CompletedTask;
        }
    }

    private static async Task SubirAsync(string banco, string senha)
    {
        await using var replica = new Replica(banco, senha);
        await replica.ExecutarAsync();
    }

    private static async Task<long> ContarAsync(string banco, string origem)
    {
        await using var fonte = NpgsqlDataSource.Create(banco);
        await using var comando = fonte.CreateCommand($"SELECT count(*) FROM {origem}");
        return (long)(await comando.ExecuteScalarAsync())!;
    }

    // A linha inteira como texto: qualquer coluna alterada muda o resultado.
    private static async Task<string> LerLinhaAsync(string banco, string email)
    {
        await using var fonte = NpgsqlDataSource.Create(banco);
        await using var comando = fonte.CreateCommand("SELECT u::text FROM identidade.usuarios u WHERE email = @email");
        comando.Parameters.AddWithValue("email", email);
        return (string)(await comando.ExecuteScalarAsync())!;
    }

    private sealed class Replica : IAsyncDisposable
    {
        private readonly LogsColetados _logs = new();
        private readonly ServiceProvider _servicos;

        public Replica(
            string banco,
            string senha,
            string email = ConfiguracaoDeTeste.GestorEmail,
            Action<IServiceCollection>? registrar = null)
        {
            var configuracao = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = banco,
                ["RabbitMq:Username"] = "sem-uso",
                ["RabbitMq:Password"] = "sem-uso",
                ["Jwt:Key"] = ConfiguracaoDeTeste.JwtKey,
                ["Seed:GestorEmail"] = email,
                ["Seed:GestorPassword"] = senha,
            }).Build();
            var services = new ServiceCollection()
                .AddLogging()
                .AddSerilog((_, logger) => logger.WriteTo.Sink(_logs), preserveStaticLogger: true)
                .AddInfrastructure(configuracao);
            registrar?.Invoke(services);
            _servicos = services.BuildServiceProvider();
        }

        /// <summary>Roda só o serviço das migrations, que termina sozinho.</summary>
        public async Task ExecutarAsync()
        {
            var servico = _servicos.GetServices<IHostedService>().OfType<MigracoesHostedService>().Single();
            await servico.StartAsync(CancellationToken.None);
            await servico.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(60));
            _servicos.GetRequiredService<EstadoMigracoes>().Concluidas.ShouldBeTrue();
        }

        public IEnumerable<LogEvent> Eventos(int id) =>
            _logs.Eventos.Where(evento =>
                evento.Properties.TryGetValue("EventId", out var valor)
                && valor is StructureValue estrutura
                && estrutura.Properties.Any(item => item.Name == "Id" && item.Value is ScalarValue { Value: int numero } && numero == id));

        public bool SenhaConfere(string senha, string hash) =>
            _servicos.GetRequiredService<IServicoDeSenha>().Verificar(senha, hash);

        public async Task<Usuario> ObterGestorAsync()
        {
            await using var escopo = _servicos.CreateAsyncScope();
            var repositorio = escopo.ServiceProvider.GetRequiredService<IUsuarioRepository>();
            var gestor = await repositorio.ObterPorEmailAsync(
                Email.Criar(ConfiguracaoDeTeste.GestorEmail), CancellationToken.None);
            return gestor.ShouldNotBeNull();
        }

        public async Task AdicionarDoadorAsync(string email)
        {
            await using var escopo = _servicos.CreateAsyncScope();
            var doador = Usuario.CriarDoador(
                NomeCompleto.Criar("Maria Exemplo"),
                Email.Criar(email),
                Cpf.Criar("52998224725"),
                "hash de teste",
                DateTimeOffset.UtcNow);
            var adicionou = await escopo.ServiceProvider.GetRequiredService<IUsuarioRepository>()
                .TentarAdicionarAsync(doador, CancellationToken.None);
            adicionou.ShouldBeTrue();
        }

        public ValueTask DisposeAsync() => _servicos.DisposeAsync();
    }
}
