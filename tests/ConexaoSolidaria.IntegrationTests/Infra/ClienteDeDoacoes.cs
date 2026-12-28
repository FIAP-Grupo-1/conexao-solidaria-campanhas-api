using System.Net;
using ConexaoSolidaria.Infrastructure.Campanhas.Mensageria;
using RabbitMQ.Client;

namespace ConexaoSolidaria.IntegrationTests.Infra;

/// <summary>Chamadas de doação pela rota real e leitura da fila do contrato.</summary>
public static class ClienteDeDoacoes
{
    public const string Rota = "/api/v1/doacoes";

    public static async Task<string> ObterTokenDeDoadorAsync(this HttpClient cliente)
    {
        var email = ClienteDeIdentidade.NovoEmail();
        using var cadastro = await cliente.CadastrarAsync(email);
        cadastro.StatusCode.ShouldBe(HttpStatusCode.Created);
        return await cliente.ObterTokenAsync(email, ClienteDeIdentidade.Senha);
    }

    public static Task<HttpResponseMessage> DoarAsync(
        this HttpClient cliente, string? token, Guid campanha, string valor = "150.00") =>
        cliente.ChamarAsync(
            HttpMethod.Post, Rota, token, $$"""{"idCampanha":"{{campanha}}","valorDoacao":{{valor}}}""");

    /// <summary>Exige 202 e devolve o id da doação.</summary>
    public static async Task<Guid> DoarComSucessoAsync(this HttpClient cliente, string token, Guid campanha)
    {
        using var resposta = await cliente.DoarAsync(token, campanha);
        resposta.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        using var doacao = await resposta.LerJsonAsync();
        return doacao.RootElement.GetProperty("id").GetGuid();
    }

    /// <summary>Tira da fila a próxima mensagem, esperando por ela.</summary>
    public static async Task<BasicGetResult> ReceberDoacaoAsync(this IChannel canal, TimeSpan limite)
    {
        BasicGetResult? entrega = null;
        await Esperar.AteAsync(
            async () => (entrega = await canal.BasicGetAsync(TopologiaDoacoes.Fila, autoAck: true)) is not null,
            limite);
        return entrega!;
    }
}
