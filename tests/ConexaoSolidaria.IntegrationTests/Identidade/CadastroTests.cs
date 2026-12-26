using System.Net;
using ConexaoSolidaria.IntegrationTests.Infra;
using Npgsql;

namespace ConexaoSolidaria.IntegrationTests.Identidade;

[Collection(ApiCollection.Nome)]
public sealed class CadastroTests(ApiFixture api) : IAsyncLifetime
{
    private readonly NpgsqlDataSource _banco = NpgsqlDataSource.Create(api.ConnectionString);

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _banco.DisposeAsync().AsTask();

    [Fact]
    public async Task Post_QuandoCorpoPedeOutroPapel_DeveCriarDoadorSemExporDadosSensiveis()
    {
        var email = ClienteDeIdentidade.NovoEmail();

        using var resposta = await api.Cliente.CadastrarAsync(email.ToUpperInvariant(), nomeCompleto: " Maria Exemplo ");

        resposta.StatusCode.ShouldBe(HttpStatusCode.Created);
        resposta.Headers.Location.ShouldBeNull();
        using var corpo = await resposta.LerJsonAsync();
        corpo.RootElement.EnumerateObject().Select(campo => campo.Name)
            .ShouldBe(["id", "nomeCompleto", "email", "papel"]);
        corpo.RootElement.GetProperty("id").GetGuid().Version.ShouldBe(7);
        corpo.RootElement.GetProperty("nomeCompleto").GetString().ShouldBe("Maria Exemplo");
        corpo.RootElement.GetProperty("email").GetString().ShouldBe(email);
        corpo.RootElement.GetProperty("papel").GetString().ShouldBe("Doador");
    }

    [Theory]
    [InlineData("529.982.247-25")]
    [InlineData("52998224725")]
    public async Task Post_QuandoCpfValido_DeveGravarSoOsDigitosEOHash(string cpf)
    {
        var email = ClienteDeIdentidade.NovoEmail();

        using var resposta = await api.Cliente.CadastrarAsync(email, cpf: cpf);

        resposta.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await ListarAsync(
            "SELECT concat_ws(' ', cpf, papel, left(senha_hash, 7), length(senha_hash)) FROM identidade.usuarios WHERE email = @valor",
            email)).ShouldBe(["52998224725 Doador $2a$12$ 60"]);
    }

    [Fact]
    public async Task Post_QuandoCpfInvalido_DeveResponder400SemGravar()
    {
        var email = ClienteDeIdentidade.NovoEmail();

        using var resposta = await api.Cliente.CadastrarAsync(email, cpf: "529.982.247-24");

        resposta.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ContarAsync(email)).ShouldBe(0);
    }

    [Fact]
    public async Task Post_QuandoEmailRepetidoEmOutraCaixa_DeveResponder409SemCitarOEmail()
    {
        var email = ClienteDeIdentidade.NovoEmail();
        using var primeira = await api.Cliente.CadastrarAsync(email);

        using var segunda = await api.Cliente.CadastrarAsync(email.ToUpperInvariant());

        primeira.StatusCode.ShouldBe(HttpStatusCode.Created);
        segunda.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        using var problema = await segunda.LerJsonAsync();
        problema.RootElement.GetProperty("title").GetString().ShouldBe("Conflito");
        problema.RootElement.GetProperty("detail").GetString().ShouldBe("Já existe um cadastro com este e-mail.");
        (await ContarAsync(email)).ShouldBe(1);
    }

    [Fact]
    public async Task Post_QuandoDoisCadastrosSimultaneos_DeveAceitarUmSo()
    {
        var email = ClienteDeIdentidade.NovoEmail();

        var respostas = await Task.WhenAll(api.Cliente.CadastrarAsync(email), api.Cliente.CadastrarAsync(email));

        respostas.Select(resposta => resposta.StatusCode)
            .ShouldBe([HttpStatusCode.Created, HttpStatusCode.Conflict], ignoreOrder: true);
        (await ContarAsync(email)).ShouldBe(1);
    }

    // Uma consulta prévia no lugar do ON CONFLICT não veria a linha pendente, e a resposta seria 500.
    [Fact]
    public async Task Post_QuandoOutraTransacaoGravaOMesmoEmail_DeveEsperarEResponder409()
    {
        var email = ClienteDeIdentidade.NovoEmail();
        await using var conexao = await _banco.OpenConnectionAsync();
        await using var transacao = await conexao.BeginTransactionAsync();
        await using var insercao = new NpgsqlCommand(
            """
            INSERT INTO identidade.usuarios (id, nome_completo, email, cpf, senha_hash, papel, criado_em)
            VALUES (gen_random_uuid(), 'Maria Exemplo', @email, '52998224725', 'hash de teste', 'Doador', now())
            """,
            conexao,
            transacao);
        insercao.Parameters.AddWithValue("email", email);
        await insercao.ExecuteNonQueryAsync();

        var cadastro = api.Cliente.CadastrarAsync(email);
        await Esperar.AteAsync(async () => await ContarInsercoesBloqueadasAsync() == 1, TimeSpan.FromSeconds(30));
        await transacao.CommitAsync();

        using var resposta = await cadastro;
        resposta.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ContarAsync(email)).ShouldBe(1);
    }

    [Fact]
    public async Task Migration_QuandoAplicada_DeveCriarColunasChaveEIndice()
    {
        (await ListarAsync(
            """
            SELECT concat_ws(' ', column_name, udt_name, character_maximum_length, is_nullable)
            FROM information_schema.columns WHERE table_schema = 'identidade' AND table_name = @valor
            """,
            "usuarios")).ShouldBe(
            [
                "id uuid NO",
                "nome_completo varchar 150 NO",
                "email varchar 254 NO",
                "cpf varchar 11 YES",
                "senha_hash varchar 60 NO",
                "papel varchar 20 NO",
                "criado_em timestamptz NO",
            ],
            ignoreOrder: true);
        (await ListarAsync(
            "SELECT indexdef FROM pg_indexes WHERE schemaname = 'identidade' AND tablename = @valor",
            "usuarios")).ShouldBe(
            [
                "CREATE UNIQUE INDEX pk_usuarios ON identidade.usuarios USING btree (id)",
                "CREATE UNIQUE INDEX ux_usuarios_email ON identidade.usuarios USING btree (email)",
            ],
            ignoreOrder: true);
    }

    [Theory]
    [InlineData("'Maiuscula@example.com', '52998224725', 'Doador'", "ck_usuarios_email_minusculo")]
    [InlineData("'sem-cpf@example.com', NULL, 'Doador'", "ck_usuarios_papel_cpf")]
    [InlineData("'com-cpf@example.com', '52998224725', 'GestorONG'", "ck_usuarios_papel_cpf")]
    [InlineData("'outro-papel@example.com', '52998224725', 'Outro'", "ck_usuarios_papel_cpf")]
    public async Task Check_QuandoLinhaForaDaRegra_DeveRejeitar(string valores, string restricao)
    {
        await using var comando = _banco.CreateCommand(
            $"""
            INSERT INTO identidade.usuarios (id, nome_completo, senha_hash, criado_em, email, cpf, papel)
            VALUES (gen_random_uuid(), 'Maria Exemplo', 'hash de teste', now(), {valores})
            """);

        var erro = await Should.ThrowAsync<PostgresException>(() => comando.ExecuteNonQueryAsync());

        erro.SqlState.ShouldBe(PostgresErrorCodes.CheckViolation);
        erro.ConstraintName.ShouldBe(restricao);
    }

    private async Task<int> ContarAsync(string email) =>
        (await ListarAsync("SELECT id::text FROM identidade.usuarios WHERE email = @valor", email)).Count;

    private async Task<int> ContarInsercoesBloqueadasAsync() =>
        (await ListarAsync(
            """
            SELECT pid::text FROM pg_stat_activity
            WHERE wait_event_type = 'Lock' AND query LIKE @valor AND pid <> pg_backend_pid()
            """,
            "%INSERT INTO identidade.usuarios%")).Count;

    private async Task<List<string>> ListarAsync(string sql, string valor)
    {
        await using var comando = _banco.CreateCommand(sql);
        comando.Parameters.AddWithValue("valor", valor);
        await using var leitor = await comando.ExecuteReaderAsync();

        var linhas = new List<string>();
        while (await leitor.ReadAsync())
            linhas.Add(leitor.GetString(0));

        return linhas;
    }
}
