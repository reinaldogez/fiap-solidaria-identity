using Npgsql;
using Testcontainers.PostgreSql;

namespace Solidaria.Identity.IntegrationTests.Suporte;

/// <summary>Um container do PostgreSQL para toda a suíte. Cada teste cria o seu próprio banco.</summary>
public class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder(
        "postgres:17-alpine"
    ).Build();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    /// <summary>Cria um banco vazio e devolve a connection string dele.</summary>
    public async Task<string> CriarBancoAsync()
    {
        string nome = $"teste_{Guid.CreateVersion7():N}";
        string connectionString = _container.GetConnectionString();

        await using var conexao = new NpgsqlConnection(connectionString);
        await conexao.OpenAsync();
        await using var comando = new NpgsqlCommand($"CREATE DATABASE {nome}", conexao);
        await comando.ExecuteNonQueryAsync();

        return new NpgsqlConnectionStringBuilder(connectionString)
        {
            Database = nome,
        }.ConnectionString;
    }
}
