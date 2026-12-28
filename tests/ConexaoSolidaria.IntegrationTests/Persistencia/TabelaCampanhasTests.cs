using ConexaoSolidaria.IntegrationTests.Infra;
using Npgsql;

namespace ConexaoSolidaria.IntegrationTests.Persistencia;

[Collection(ApiCollection.Nome)]
public sealed class TabelaCampanhasTests(ApiFixture api) : IAsyncLifetime
{
    private readonly NpgsqlDataSource _banco = NpgsqlDataSource.Create(api.ConnectionString);

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _banco.DisposeAsync().AsTask();

    [Fact]
    public async Task Migration_QuandoAplicada_DeveCriarAsColunas() =>
        (await ListarAsync(
            """
            SELECT concat_ws(' ', column_name, udt_name, character_maximum_length,
                   CASE WHEN udt_name = 'numeric' THEN numeric_precision || ',' || numeric_scale END, is_nullable)
            FROM information_schema.columns WHERE table_schema = 'campanhas' AND table_name = 'campanhas'
            """)).ShouldBe(
            [
                "id uuid NO",
                "titulo varchar 150 NO",
                "descricao varchar 2000 NO",
                "data_inicio timestamptz NO",
                "data_fim timestamptz NO",
                "meta_financeira numeric 18,2 NO",
                "status varchar 20 NO",
                "criado_em timestamptz NO",
            ],
            ignoreOrder: true);

    // A lista inteira: prova também que não há chave estrangeira nem índice além da chave primária.
    [Fact]
    public async Task Migration_QuandoAplicada_DeveCriarSoAChaveEOsTresChecks()
    {
        (await ListarAsync(
            "SELECT concat_ws(' ', contype, conname) FROM pg_constraint WHERE conrelid = 'campanhas.campanhas'::regclass"))
            .ShouldBe(
                [
                    "p pk_campanhas",
                    "c ck_campanhas_meta_financeira",
                    "c ck_campanhas_periodo",
                    "c ck_campanhas_status",
                ],
                ignoreOrder: true);
        (await ListarAsync("SELECT indexdef FROM pg_indexes WHERE schemaname = 'campanhas' AND tablename = 'campanhas'"))
            .ShouldBe(["CREATE UNIQUE INDEX pk_campanhas ON campanhas.campanhas USING btree (id)"]);
    }

    // Cada linha quebra uma regra só.
    [Theory]
    [InlineData("now(), now(), 0, 'Ativa'", "ck_campanhas_meta_financeira")]
    [InlineData("now(), now() - interval '1 second', 1, 'Ativa'", "ck_campanhas_periodo")]
    [InlineData("now(), now(), 1, 'ativa'", "ck_campanhas_status")]
    public async Task Check_QuandoLinhaForaDaRegra_DeveRejeitar(string valores, string restricao)
    {
        await using var comando = _banco.CreateCommand(
            $"""
            INSERT INTO campanhas.campanhas
                (id, titulo, descricao, criado_em, data_inicio, data_fim, meta_financeira, status)
            VALUES (gen_random_uuid(), 'Campanha de teste', 'x', now(), {valores})
            """);

        var erro = await Should.ThrowAsync<PostgresException>(() => comando.ExecuteNonQueryAsync());

        erro.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        erro.ConstraintName.ShouldBe(restricao);
    }

    private async Task<List<string>> ListarAsync(string sql)
    {
        await using var comando = _banco.CreateCommand(sql);
        await using var leitor = await comando.ExecuteReaderAsync();

        var linhas = new List<string>();
        while (await leitor.ReadAsync())
            linhas.Add(leitor.GetString(0));

        return linhas;
    }
}
