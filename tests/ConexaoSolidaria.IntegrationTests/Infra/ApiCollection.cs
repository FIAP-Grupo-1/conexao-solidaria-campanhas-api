namespace ConexaoSolidaria.IntegrationTests.Infra;

[CollectionDefinition(Nome)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Nome = "Api";
}
