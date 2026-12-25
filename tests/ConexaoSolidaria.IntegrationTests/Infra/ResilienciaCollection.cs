namespace ConexaoSolidaria.IntegrationTests.Infra;

[CollectionDefinition(Nome)]
public sealed class ResilienciaCollection : ICollectionFixture<ResilienciaFixture>
{
    public const string Nome = "Resiliencia";
}
