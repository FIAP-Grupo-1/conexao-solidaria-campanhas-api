using ConexaoSolidaria.IntegrationTests.Infra;
using Npgsql;

namespace ConexaoSolidaria.IntegrationTests.Persistencia;

[Collection(ApiCollection.Nome)]
public sealed class TabelasDeDoacoesTests(ApiFixture api) : IAsyncLifetime
{
    private readonly NpgsqlDataSource _banco = NpgsqlDataSource.Create(api.ConnectionString);

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _banco.DisposeAsync().AsTask();

    [Fact]
    public async Task Migration_QuandoAplicada_DeveCriarAsColunas() =>
        (await ListarAsync(
            """
            SELECT concat_ws(' ', table_name, column_name, udt_name, character_maximum_length,
                   CASE WHEN udt_name = 'numeric' THEN numeric_precision || ',' || numeric_scale END, is_nullable)
            FROM information_schema.columns WHERE table_schema = 'campanhas' AND table_name IN ('doacoes', 'outbox')
            """)).ShouldBe(
            [
                "doacoes id uuid NO",
                "doacoes campanha_id uuid NO",
                "doacoes doador_id uuid NO",
                "doacoes valor numeric 18,2 NO",
                "doacoes recebida_em timestamptz NO",
                "outbox id uuid NO",
                "outbox conteudo text NO",
                "outbox correlation_id varchar 64 NO",
                "outbox criado_em timestamptz NO",
                "outbox publicado_em timestamptz YES",
            ],
            ignoreOrder: true);

    // As listas inteiras: provam também que não há chave estrangeira para identidade.
    [Fact]
    public async Task Migration_QuandoAplicada_DeveCriarSoEstasRestricoesEIndices()
    {
        (await ListarAsync(
            """
            SELECT conname || ' ' || pg_get_constraintdef(oid) FROM pg_constraint
            WHERE conrelid IN ('campanhas.doacoes'::regclass, 'campanhas.outbox'::regclass)
            """)).ShouldBe(
            [
                "pk_doacoes PRIMARY KEY (id)",
                "ck_doacoes_valor CHECK ((valor > (0)::numeric))",
                "fk_doacoes_campanhas FOREIGN KEY (campanha_id) REFERENCES campanhas.campanhas(id) ON DELETE RESTRICT",
                "pk_outbox PRIMARY KEY (id)",
            ],
            ignoreOrder: true);
        (await ListarAsync(
            """
            SELECT indexdef FROM pg_indexes
            WHERE schemaname = 'campanhas' AND tablename IN ('doacoes', 'outbox') AND indexname NOT LIKE 'pk_%'
            """)).ShouldBe(
            [
                "CREATE INDEX ix_doacoes_campanha_id ON campanhas.doacoes USING btree (campanha_id)",
                "CREATE INDEX ix_outbox_pendentes ON campanhas.outbox USING btree (criado_em) WHERE (publicado_em IS NULL)",
            ],
            ignoreOrder: true);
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
