using Npgsql;

namespace Solidaria.Identity.IntegrationTests.Suporte;

[Collection(PostgresCollection.Nome)]
public class PostgresFixtureTests(PostgresFixture postgres)
{
    [Fact]
    public async Task CriarBancoAsync_DuasChamadas_CriaBancosVaziosDeNomesDiferentes()
    {
        string primeiro = await postgres.CriarBancoAsync();
        string segundo = await postgres.CriarBancoAsync();

        Assert.NotEqual(
            await ConsultarAsync<string>(primeiro, "SELECT current_database()"),
            await ConsultarAsync<string>(segundo, "SELECT current_database()")
        );
        Assert.Equal(0, await ContarTabelasAsync(primeiro));
        Assert.Equal(0, await ContarTabelasAsync(segundo));
    }

    [Fact]
    public async Task CriarBancoAsync_ServidorDoContainer_EhPostgres17()
    {
        string connectionString = await postgres.CriarBancoAsync();

        string versao = await ConsultarAsync<string>(connectionString, "SHOW server_version");

        Assert.StartsWith("17.", versao, StringComparison.Ordinal);
    }

    private static Task<long> ContarTabelasAsync(string connectionString) =>
        ConsultarAsync<long>(
            connectionString,
            "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'public'"
        );

    private static async Task<T> ConsultarAsync<T>(string connectionString, string sql)
    {
        await using var conexao = new NpgsqlConnection(connectionString);
        await conexao.OpenAsync();
        await using var comando = new NpgsqlCommand(sql, conexao);

        return (T)(await comando.ExecuteScalarAsync())!;
    }
}
