using System.Reflection;
using ConexaoSolidaria.Application.Campanhas.Eventos;
using ConexaoSolidaria.Domain.Compartilhado.Excecoes;
using ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia;
using NetArchTest.Rules;

namespace ConexaoSolidaria.UnitTests.Arquitetura;

public sealed class DependenciasTests
{
    private static readonly Assembly Dominio = typeof(DomainException).Assembly;
    private static readonly Assembly Aplicacao = typeof(DoacaoRecebidaEvent).Assembly;
    private static readonly Assembly Infraestrutura = typeof(AppDbContext).Assembly;

    [Fact]
    public void Domain_QuandoCompilado_DeveReferenciarSoSystem()
    {
        Types.InAssembly(Dominio).GetTypes().ShouldNotBeEmpty();

        // netstandard: o coverlet injeta essa referência quando a cobertura é medida.
        Dominio.GetReferencedAssemblies()
            .Select(referencia => referencia.Name!)
            .Where(nome => !nome.StartsWith("System.", StringComparison.Ordinal) && nome != "netstandard")
            .ShouldBeEmpty();
    }

    [Fact]
    public void Application_QuandoCompilada_NaoDeveDependerDeCamadaExternaNemDeInfraestrutura() =>
        DeveIgnorar(
            Aplicacao,
            "ConexaoSolidaria.Infrastructure",
            "ConexaoSolidaria.API",
            "Microsoft.EntityFrameworkCore",
            "Npgsql",
            "RabbitMQ",
            "Microsoft.AspNetCore");

    [Fact]
    public void Infrastructure_QuandoCompilada_NaoDeveDependerDaApi() =>
        DeveIgnorar(Infraestrutura, "ConexaoSolidaria.API");

    /// <summary>Prova que a verificação enxerga dependências: a Infrastructure usa RabbitMQ.</summary>
    [Fact]
    public void Regra_QuandoDependenciaExiste_DeveFalhar() =>
        Types.InAssembly(Infraestrutura).ShouldNot().HaveDependencyOnAny("RabbitMQ").GetResult()
            .IsSuccessful.ShouldBeFalse();

    /// <summary>Exige tipos na combinação: sem eles, a regra passaria sem verificar nada.</summary>
    [Theory]
    [InlineData("Domain", "Identidade", "Campanhas")]
    [InlineData("Domain", "Campanhas", "Identidade")]
    [InlineData("Domain", "Compartilhado", "Identidade", "Campanhas")]
    [InlineData("Application", "Compartilhado", "Identidade", "Campanhas")]
    [InlineData("Application", "Identidade", "Campanhas")]
    [InlineData("Application", "Campanhas", "Identidade")]
    [InlineData("Infrastructure", "Identidade", "Campanhas")]
    [InlineData("Infrastructure", "Campanhas", "Identidade")]
    [InlineData("Infrastructure", "Compartilhado", "Identidade", "Campanhas")]
    public void Modulo_QuandoCompilado_NaoDeveDependerDosModulosProibidos(
        string camada, string modulo, params string[] proibidos)
    {
        var assembly = new[] { Dominio, Aplicacao, Infraestrutura }
            .Single(item => item.GetName().Name == $"ConexaoSolidaria.{camada}");
        var tipos = Types.InAssembly(assembly).That().ResideInNamespaceStartingWith($"ConexaoSolidaria.{camada}.{modulo}");
        var namespacesProibidos = proibidos
            .SelectMany(proibido => new[] { "Domain", "Application", "Infrastructure" }
                .Select(origem => $"ConexaoSolidaria.{origem}.{proibido}"))
            .ToArray();

        tipos.GetTypes().ShouldNotBeEmpty();
        (tipos.ShouldNot().HaveDependencyOnAny(namespacesProibidos).GetResult().FailingTypeNames ?? []).ShouldBeEmpty();
    }

    private static void DeveIgnorar(Assembly assembly, params string[] proibidas)
    {
        Types.InAssembly(assembly).GetTypes().ShouldNotBeEmpty();

        var resultado = Types.InAssembly(assembly).ShouldNot().HaveDependencyOnAny(proibidas).GetResult();

        (resultado.FailingTypeNames ?? []).ShouldBeEmpty();
    }
}
