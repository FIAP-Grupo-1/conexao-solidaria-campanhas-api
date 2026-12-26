using ConexaoSolidaria.API.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ConexaoSolidaria.UnitTests.API;

public sealed class LimiteDeRequisicoesConfigTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("1")]
    public void AddLimiteDeRequisicoes_QuandoLimiteAusenteOuValido_NaoDeveLancar(string? valor) =>
        Should.NotThrow(() => new ServiceCollection().AddLimiteDeRequisicoes(Montar(valor)));

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1.5")]
    public void AddLimiteDeRequisicoes_QuandoLimiteInvalido_DeveLancarSemCitarOValor(string valor) =>
        Should.Throw<InvalidOperationException>(() => new ServiceCollection().AddLimiteDeRequisicoes(Montar(valor)))
            .Message.ShouldBe(
                "Configuração inválida: a variável de ambiente RateLimiting__AuthPermitLimit deve ser um número inteiro maior ou igual a 1.");

    private static IConfiguration Montar(string? valor) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["RateLimiting:AuthPermitLimit"] = valor })
            .Build();
}
