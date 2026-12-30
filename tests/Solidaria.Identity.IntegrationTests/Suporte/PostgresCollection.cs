namespace Solidaria.Identity.IntegrationTests.Suporte;

[CollectionDefinition(Nome)]
public class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Nome = "PostgreSQL";
}
