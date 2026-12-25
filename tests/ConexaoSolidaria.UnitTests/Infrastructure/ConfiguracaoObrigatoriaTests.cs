using ConexaoSolidaria.Infrastructure.Campanhas.Mensageria;
using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using ConexaoSolidaria.Infrastructure.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ConexaoSolidaria.UnitTests.Infrastructure;

public sealed class ConfiguracaoObrigatoriaTests
{
    private static readonly Dictionary<string, string?> Completa = new()
    {
        ["ConnectionStrings:DefaultConnection"] = "Host=valor-do-banco",
        ["RabbitMq:Username"] = "valor-do-usuario",
        ["RabbitMq:Password"] = "valor-da-senha",
    };

    public static TheoryData<string, string, string?> Ausentes
    {
        get
        {
            var casos = new TheoryData<string, string, string?>();
            foreach (var valor in new[] { null, "", "   " })
            {
                casos.Add("ConnectionStrings:DefaultConnection", "ConnectionStrings__DefaultConnection", valor);
                casos.Add("RabbitMq:Username", "RabbitMq__Username", valor);
                casos.Add("RabbitMq:Password", "RabbitMq__Password", valor);
            }

            return casos;
        }
    }

    [Theory]
    [MemberData(nameof(Ausentes))]
    public void AddInfrastructure_QuandoFaltaConfiguracaoObrigatoria_DeveLancarCitandoSoAVariavel(
        string chave, string variavel, string? valor)
    {
        var configuracao = Montar(new Dictionary<string, string?>(Completa) { [chave] = valor });

        var erro = Should.Throw<InvalidOperationException>(() => new ServiceCollection().AddInfrastructure(configuracao));

        // Igualdade exata: prova também que nenhum valor de configuração aparece na mensagem.
        erro.Message.ShouldBe($"Configuração obrigatória ausente: defina a variável de ambiente {variavel}.");
    }

    [Fact]
    public void AddInfrastructure_QuandoConfiguracaoCompleta_NaoDeveLancar() =>
        Should.NotThrow(() => new ServiceCollection().AddInfrastructure(Montar(Completa)));

    [Fact]
    public void AddInfrastructure_QuandoConfiguracaoCompleta_DeveRegistrarMigracoesETopologia()
    {
        var services = new ServiceCollection().AddInfrastructure(Montar(Completa));

        services.Where(servico => servico.ServiceType == typeof(IHostedService))
            .Select(servico => servico.ImplementationType)
            .ShouldBe([typeof(MigracoesHostedService), typeof(TopologiaHostedService)]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("porta-invalida")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("65536")]
    [InlineData("5672.5")]
    public void AddInfrastructure_QuandoPortaDoRabbitMqInvalida_DeveLancarCitandoSoAVariavel(string porta)
    {
        var configuracao = Montar(new Dictionary<string, string?>(Completa) { ["RabbitMq:Port"] = porta });

        var erro = Should.Throw<InvalidOperationException>(() => new ServiceCollection().AddInfrastructure(configuracao));

        erro.Message.ShouldBe(
            "Configuração inválida: a variável de ambiente RabbitMq__Port deve ser um número inteiro de 1 a 65535.");
    }

    [Theory]
    [InlineData("1")]
    [InlineData("5672")]
    [InlineData("65535")]
    public void AddInfrastructure_QuandoPortaDoRabbitMqValida_NaoDeveLancar(string porta) =>
        Should.NotThrow(() => new ServiceCollection().AddInfrastructure(
            Montar(new Dictionary<string, string?>(Completa) { ["RabbitMq:Port"] = porta })));

    private static IConfiguration Montar(Dictionary<string, string?> valores) =>
        new ConfigurationBuilder().AddInMemoryCollection(valores).Build();
}
