using BilliardManager.Security;
using Npgsql;

namespace BilliardManager.Data;

/// <summary>Nơi duy nhất phụ thuộc vào thư viện Npgsql.</summary>
public static class StoreRegistration
{
    public static void AddPostgres(IServiceCollection services, IConfiguration config)
    {
        var cs = config.GetConnectionString("Db")
            ?? throw new InvalidOperationException("Thiếu cấu hình ConnectionStrings__Db.");
        services.AddSingleton<System.Data.Common.DbDataSource>(_ => NpgsqlDataSource.Create(cs));
        services.AddSingleton<PostgresStore>();
        services.AddSingleton<IStore>(sp => sp.GetRequiredService<PostgresStore>());
    }

    public static async Task InitialiseAsync(WebApplication app)
    {
        await app.Services.GetRequiredService<PostgresStore>().CreateSchemaAsync();
        await app.Services.GetRequiredService<AccountService>()
            .EnsureFirstAdminAsync(app.Configuration["ADMIN_PASSWORD"]);
    }
}
