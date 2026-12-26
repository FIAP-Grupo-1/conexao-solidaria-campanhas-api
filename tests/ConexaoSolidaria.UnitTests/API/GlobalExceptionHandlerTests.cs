using ConexaoSolidaria.API.Configuration;
using ConexaoSolidaria.Domain.Compartilhado.Excecoes;
using Microsoft.AspNetCore.Http;

namespace ConexaoSolidaria.UnitTests.API;

public sealed class GlobalExceptionHandlerTests
{
    private const string Mensagem = "mensagem da exceção";
    private const string DetalheIlegivel = "A requisição não pôde ser lida. Verifique o formato dos dados enviados.";

    public static TheoryData<Exception, int, string> Casos => new()
    {
        { new ValidacaoDeTeste(), 400, Mensagem },
        { new NaoAutenticadoDeTeste(), 401, Mensagem },
        { new NaoEncontradoDeTeste(), 404, Mensagem },
        { new ConflitoDeTeste(), 409, Mensagem },
        { new RegraDeTeste(), 422, Mensagem },
        { new BadHttpRequestException("interno do Kestrel"), 400, DetalheIlegivel },
        { new BadHttpRequestException("interno do Kestrel", 413), 413, DetalheIlegivel },
        { new InvalidOperationException("Password=segredo"), 500, "Ocorreu um erro inesperado ao processar a requisição." },
    };

    [Theory]
    [MemberData(nameof(Casos))]
    public void Mapear_QuandoExcecaoRecebida_DeveDevolverStatusEDetalheDoCatalogo(
        Exception excecao, int status, string detalhe) =>
        GlobalExceptionHandler.Mapear(excecao).ShouldBe((status, detalhe));

    private sealed class ValidacaoDeTeste() : ValidacaoException(Mensagem);

    private sealed class NaoAutenticadoDeTeste() : NaoAutenticadoException(Mensagem);

    private sealed class NaoEncontradoDeTeste() : NaoEncontradoException(Mensagem);

    private sealed class ConflitoDeTeste() : ConflitoException(Mensagem);

    private sealed class RegraDeTeste() : RegraNegocioException(Mensagem);
}
