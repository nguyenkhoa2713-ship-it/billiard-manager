using System.Data.Common;
using BilliardManager.Data;
using Npgsql;

/// <summary>Tạo một database trống riêng cho kiểm thử, không đụng vào dữ liệu thật.</summary>
static class TestDatabase
{
    public static async Task<IStore> CreateAsync(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        await using (var admin = NpgsqlDataSource.Create(builder.ConnectionString))
        {
            await using var drop = admin.CreateCommand("DROP DATABASE IF EXISTS bida_test WITH (FORCE)");
            await drop.ExecuteNonQueryAsync();
            await using var create = admin.CreateCommand("CREATE DATABASE bida_test");
            await create.ExecuteNonQueryAsync();
        }
        builder.Database = "bida_test";
        var store = new PostgresStore(NpgsqlDataSource.Create(builder.ConnectionString));
        await store.CreateSchemaAsync();
        return store;
    }
}
