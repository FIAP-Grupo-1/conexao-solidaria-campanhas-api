using System.Net;
using ConexaoSolidaria.IntegrationTests.Infra;
using Npgsql;
using Serilog.Events;

namespace ConexaoSolidaria.IntegrationTests.Identidade;

/// <summary>
/// Procura os valores enviados em tudo o que a API e o PostgreSQL registraram. O nome e o CPF são só desta classe:
/// outros testes provocam de propósito erros que o PostgreSQL registra com a linha inteira.
/// </summary>
[Collection(ApiCollection.Nome)]
public sealed class DadosSensiveisTests(ApiFixture api)
{
    private const string Nome = "Joana Sigilosa";
    private const string CpfComMascara = "111.444.777-35";
    private const string CpfSemMascara = "11144477735";
    private const string SenhaCerta = "senha certa e sigilosa";
    private const string SenhaErrada = "senha errada e sigilosa";

    [Fact]
    public async Task Requisicoes_QuandoCadastroELogin_NaoDevemExporDadosEmLogNemEmResposta()
    {
        var email = ClienteDeIdentidade.NovoEmail();
        var emailEnviado = email.Replace("doador", "Doador");
        using var cadastro = await api.Cliente.CadastrarAsync(emailEnviado, SenhaCerta, CpfComMascara, Nome);
        using var conflito = await api.Cliente.CadastrarAsync(emailEnviado, SenhaCerta, CpfSemMascara, Nome);
        using var loginCerto = await api.Cliente.EntrarAsync(emailEnviado, SenhaCerta);
        using var loginErrado = await api.Cliente.EntrarAsync(emailEnviado, SenhaErrada);
        HttpResponseMessage[] respostas = [cadastro, conflito, loginCerto, loginErrado];
        respostas.Select(resposta => resposta.StatusCode).ShouldBe(
            [HttpStatusCode.Created, HttpStatusCode.Conflict, HttpStatusCode.OK, HttpStatusCode.Unauthorized]);

        string[] segredos =
        [
            SenhaCerta,
            SenhaErrada,
            await LerHashAsync(email),
            CpfComMascara,
            CpfSemMascara,
            ConfiguracaoDeTeste.JwtKey,
            ConfiguracaoDeTeste.GestorPassword,
        ];
        foreach (var resposta in respostas)
            NaoDeveConter(await resposta.Content.ReadAsStringAsync(), segredos);

        // O log HTTP sai depois da resposta: sem esperar por ele, a busca passaria antes da hora.
        foreach (var resposta in respostas)
            await EsperarLogHttpAsync(resposta.Headers.GetValues("X-Correlation-Id").Single());

        using var corpoDoLogin = await loginCerto.LerJsonAsync();
        string[] proibidosNoLog =
        [
            .. segredos,
            email,
            emailEnviado,
            Nome,
            corpoDoLogin.RootElement.GetProperty("accessToken").GetString()!,
            await LerHashAsync(ConfiguracaoDeTeste.GestorEmail),
        ];
        NaoDeveConter(string.Join('\n', api.Logs.Eventos.Select(EscreverTudo)), proibidosNoLog);
        NaoDeveConter(await api.LerLogsDoPostgresAsync(), proibidosNoLog);
    }

    // A mensagem da falha cita só a posição: o valor não pode ir para a saída do teste.
    private static void NaoDeveConter(string texto, string[] proibidos)
    {
        texto.ShouldNotBeNullOrEmpty();
        for (var posicao = 0; posicao < proibidos.Length; posicao++)
        {
            texto.Contains(proibidos[posicao], StringComparison.Ordinal)
                .ShouldBeFalse($"o valor proibido de índice {posicao} apareceu");
        }
    }

    private static string EscreverTudo(LogEvent evento) =>
        $"{evento.RenderMessage()} {string.Join(' ', evento.Properties)} {evento.Exception}";

    private Task EsperarLogHttpAsync(string correlationId) =>
        Esperar.AteAsync(
            () => Task.FromResult(api.Logs.DaRequisicao(correlationId).Any(evento =>
                evento.MessageTemplate.Text.StartsWith("HTTP ", StringComparison.Ordinal))),
            TimeSpan.FromSeconds(10));

    private async Task<string> LerHashAsync(string email)
    {
        await using var banco = NpgsqlDataSource.Create(api.ConnectionString);
        await using var comando = banco.CreateCommand("SELECT senha_hash FROM identidade.usuarios WHERE email = @email");
        comando.Parameters.AddWithValue("email", email);
        return (string)(await comando.ExecuteScalarAsync()).ShouldNotBeNull();
    }
}
