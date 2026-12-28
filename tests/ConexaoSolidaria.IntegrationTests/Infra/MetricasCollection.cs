namespace ConexaoSolidaria.IntegrationTests.Infra;

/// <summary>
/// Roda sem nenhuma outra API no processo: os medidores do .NET têm o mesmo nome em todas, e a que é encerrada
/// interrompe a contagem das outras. Fora dos testes, cada processo tem uma API só.
/// </summary>
[CollectionDefinition(Nome, DisableParallelization = true)]
public sealed class MetricasCollection : ICollectionFixture<ApiSemDependencias>
{
    public const string Nome = "Metricas";
}
