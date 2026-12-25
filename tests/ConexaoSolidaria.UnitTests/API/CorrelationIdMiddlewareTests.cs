using ConexaoSolidaria.API.Configuration;

namespace ConexaoSolidaria.UnitTests.API;

public sealed class CorrelationIdMiddlewareTests
{
    public static TheoryData<string> Validos => ["a", new string('a', 64), "prova-1", "A.b_c-9"];

    public static TheoryData<string?> Invalidos =>
        [null, "", new string('a', 65), "com espaco", "abc\n", "acentuação", "a,b"];

    [Theory]
    [MemberData(nameof(Validos))]
    public void Resolver_QuandoFormatoAceito_DeveDevolverOMesmoValor(string recebido) =>
        CorrelationIdMiddleware.Resolver(recebido).ShouldBe(recebido);

    [Theory]
    [MemberData(nameof(Invalidos))]
    public void Resolver_QuandoFormatoInvalido_DeveGerarNovoGuid(string? recebido)
    {
        var resolvido = CorrelationIdMiddleware.Resolver(recebido);

        resolvido.ShouldNotBe(recebido);
        Guid.TryParse(resolvido, out _).ShouldBeTrue();
    }
}
