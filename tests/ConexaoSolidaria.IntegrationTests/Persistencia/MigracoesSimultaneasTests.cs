using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using ConexaoSolidaria.IntegrationTests.Infra;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace ConexaoSolidaria.IntegrationTests.Persistencia;

[Collection(ApiCollection.Nome)]
public sealed class MigracoesSimultaneasTests(ApiFixture api) : IAsyncLifetime
{
    public Task InitializeAsync() => api.LimparAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task ExecuteAsync_QuandoDuasReplicasMigramBancoVazio_DeveConcluirAsDuasComUmRegistroNoHistorico()
    {
        var connectionString = await CriarBancoVazioAsync();
        await using var replicaA = CriarReplica(connectionString);
        await using var replicaB = CriarReplica(connectionString);
        using var servicoA = CriarServico(replicaA);
        using var servicoB = CriarServico(replicaB);

        await Task.WhenAll(servicoA.StartAsync(CancellationToken.None), servicoB.StartAsync(CancellationToken.None));
        await Esperar.AteAsync(
            () => Task.FromResult(Concluiu(replicaA) && Concluiu(replicaB)),
            TimeSpan.FromSeconds(60));

        await using var banco = NpgsqlDataSource.Create(connectionString);
        await using var comando = banco.CreateCommand("SELECT count(*) FROM public.\"__EFMigrationsHistory\"");
        (await comando.ExecuteScalarAsync()).ShouldBe(1L);
    }

    private async Task<string> CriarBancoVazioAsync()
    {
        var nome = $"vazio_{Guid.NewGuid():N}";
        await using var banco = NpgsqlDataSource.Create(api.ConnectionString);
        await using var comando = banco.CreateCommand($"CREATE DATABASE {nome}");
        await comando.ExecuteNonQueryAsync();

        // Sem pool: a conexão não fica aberta depois do teste.
        return new NpgsqlConnectionStringBuilder(api.ConnectionString) { Database = nome, Pooling = false }.ConnectionString;
    }

    private static ServiceProvider CriarReplica(string connectionString) =>
        new ServiceCollection()
            .AddDbContext<AppDbContext>(options => AppDbContext.Configurar(options, connectionString))
            .AddSingleton<EstadoMigracoes>()
            .BuildServiceProvider();

    private static MigracoesHostedService CriarServico(ServiceProvider replica) =>
        new(
            replica.GetRequiredService<IServiceScopeFactory>(),
            replica.GetRequiredService<EstadoMigracoes>(),
            TimeProvider.System,
            NullLogger<MigracoesHostedService>.Instance);

    private static bool Concluiu(ServiceProvider replica) =>
        replica.GetRequiredService<EstadoMigracoes>().Concluidas;
}
