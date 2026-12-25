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

    private static void DeveIgnorar(Assembly assembly, params string[] proibidas)
    {
        Types.InAssembly(assembly).GetTypes().ShouldNotBeEmpty();

        var resultado = Types.InAssembly(assembly).ShouldNot().HaveDependencyOnAny(proibidas).GetResult();

        (resultado.FailingTypeNames ?? []).ShouldBeEmpty();
    }
}
