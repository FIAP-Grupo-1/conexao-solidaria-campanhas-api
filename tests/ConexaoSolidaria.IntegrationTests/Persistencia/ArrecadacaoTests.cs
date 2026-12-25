using ConexaoSolidaria.IntegrationTests.Infra;
using Npgsql;

namespace ConexaoSolidaria.IntegrationTests.Persistencia;

[Collection(ApiCollection.Nome)]
public sealed class ArrecadacaoTests(ApiFixture api) : IAsyncLifetime
{
    private readonly NpgsqlDataSource _banco = NpgsqlDataSource.Create(api.ConnectionString);

    public Task InitializeAsync() => api.LimparAsync();

    public Task DisposeAsync() => _banco.DisposeAsync().AsTask();

    [Theory]
    [InlineData("totais_campanha", "campanha_id uuid NO;valor_total numeric(18,2) NO;atualizado_em timestamptz NO")]
    [InlineData(
        "doacoes_processadas",
        "doacao_id uuid NO;campanha_id uuid NO;valor numeric(18,2) NO;processado_em timestamptz NO")]
    public async Task Migration_QuandoAplicada_DeveCriarColunasDoContrato(string tabela, string esperadas)
    {
        const string sql = """
            SELECT column_name || ' ' || udt_name
                   || CASE WHEN udt_name = 'numeric' THEN '(' || numeric_precision || ',' || numeric_scale || ')' ELSE '' END
                   || ' ' || is_nullable
            FROM information_schema.columns
            WHERE table_schema = 'arrecadacao' AND table_name = @tabela
            """;

        var colunas = await ListarAsync(sql, tabela);

        colunas.ShouldBe(esperadas.Split(';'), ignoreOrder: true);
    }

    [Theory]
    [InlineData("totais_campanha", "pk_totais_campanha campanha_id")]
    [InlineData("doacoes_processadas", "pk_doacoes_processadas doacao_id")]
    public async Task Migration_QuandoAplicada_DeveCriarChavePrimariaDoContrato(string tabela, string esperada)
    {
        const string sql = """
            SELECT c.constraint_name || ' ' || k.column_name
            FROM information_schema.table_constraints c
            JOIN information_schema.key_column_usage k USING (constraint_schema, constraint_name)
            WHERE c.table_schema = 'arrecadacao' AND c.table_name = @tabela AND c.constraint_type = 'PRIMARY KEY'
            """;

        (await ListarAsync(sql, tabela)).ShouldBe([esperada]);
    }

    [Theory]
    [InlineData("INSERT INTO arrecadacao.totais_campanha (campanha_id, valor_total) VALUES (gen_random_uuid(), -1)")]
    [InlineData("INSERT INTO arrecadacao.doacoes_processadas (doacao_id, campanha_id, valor) VALUES (gen_random_uuid(), gen_random_uuid(), 0)")]
    public async Task Check_QuandoValorForaDaRegra_DeveRejeitar(string sql)
    {
        await using var comando = _banco.CreateCommand(sql);

        var erro = await Should.ThrowAsync<PostgresException>(() => comando.ExecuteNonQueryAsync());

        erro.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
    }

    [Fact]
    public async Task SqlDoContrato_QuandoDoacaoRepetida_DeveSomarUmaVezSo()
    {
        var (doacao, campanha) = (Guid.NewGuid(), Guid.NewGuid());

        (await RegistrarAsync(doacao, campanha, 10.50m)).ShouldBe(1);
        (await RegistrarAsync(doacao, campanha, 10.50m)).ShouldBe(0);

        (await ObterTotalAsync(campanha)).ShouldBe(10.50m);
    }

    [Fact]
    public async Task SqlDoContrato_QuandoVinteDoacoesSimultaneas_DeveSomarTodas()
    {
        var campanha = Guid.NewGuid();

        var linhas = await Task.WhenAll(
            Enumerable.Range(0, 20).Select(_ => RegistrarAsync(Guid.NewGuid(), campanha, 10.50m)));

        linhas.ShouldAllBe(quantidade => quantidade == 1);
        (await ObterTotalAsync(campanha)).ShouldBe(210.00m);
    }

    private async Task<List<string>> ListarAsync(string sql, string tabela)
    {
        await using var comando = _banco.CreateCommand(sql);
        comando.Parameters.AddWithValue("tabela", tabela);
        await using var leitor = await comando.ExecuteReaderAsync();

        var linhas = new List<string>();
        while (await leitor.ReadAsync())
            linhas.Add(leitor.GetString(0));

        return linhas;
    }

    private async Task<int> RegistrarAsync(Guid doacao, Guid campanha, decimal valor)
    {
        await using var comando = _banco.CreateCommand(LerSqlDoContrato());
        comando.Parameters.AddWithValue("doacao_id", doacao);
        comando.Parameters.AddWithValue("campanha_id", campanha);
        comando.Parameters.AddWithValue("valor", valor);
        return await comando.ExecuteNonQueryAsync();
    }

    private async Task<decimal> ObterTotalAsync(Guid campanha)
    {
        await using var comando = _banco.CreateCommand(
            "SELECT valor_total FROM arrecadacao.totais_campanha WHERE campanha_id = @campanha_id");
        comando.Parameters.AddWithValue("campanha_id", campanha);
        return (decimal)(await comando.ExecuteScalarAsync())!;
    }

    private static string LerSqlDoContrato()
    {
        var contrato = File
            .ReadAllText(Path.Combine(AppContext.BaseDirectory, "docs", "contrato-doacao-recebida.md"))
            .ReplaceLineEndings("\n");
        const string inicio = "<!-- sql:registrar-doacao -->\n```sql\n";
        var posicao = contrato.IndexOf(inicio, StringComparison.Ordinal);
        posicao.ShouldBeGreaterThan(-1);

        var sql = contrato[(posicao + inicio.Length)..];
        return sql[..sql.IndexOf("\n```", StringComparison.Ordinal)];
    }
}
