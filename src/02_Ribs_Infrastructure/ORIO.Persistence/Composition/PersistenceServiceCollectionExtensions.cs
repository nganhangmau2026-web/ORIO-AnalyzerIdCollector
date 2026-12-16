using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ORIO.Core.Contracts;
using ORIO.Persistence.Context;
using ORIO.Persistence.Maintenance;
using ORIO.Persistence.Repositories;

namespace ORIO.Persistence.Composition;

public static class PersistenceServiceCollectionExtensions
{
    public static IServiceCollection AddOrioPersistence(
        this IServiceCollection services,
        string databaseFilePath,
        int busyTimeoutMs = 5000)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseFilePath);

        var options = new PersistenceOptions
        {
            DatabaseFilePath = databaseFilePath,
            BusyTimeoutMs = busyTimeoutMs
        };

        var pragmaInterceptor = new SqlitePragmaInterceptor(busyTimeoutMs);

        services.TryAddSingleton(options);
        services.TryAddSingleton(pragmaInterceptor);

        string connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databaseFilePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString();

        services.AddDbContext<OrioDbContext>((sp, dbOptions) =>
        {
            dbOptions.UseSqlite(connectionString);
            dbOptions.AddInterceptors(sp.GetRequiredService<SqlitePragmaInterceptor>());
        });

        services.TryAddScoped<IDeviceRepository, DeviceRepository>();
        services.TryAddScoped<IParserProfileRepository, ParserProfileRepository>();
        services.TryAddScoped<IIdEventRepository, IdEventRepository>();
        services.TryAddScoped<IConnectionLogRepository, ConnectionLogRepository>();
        services.TryAddScoped<IAuditLogRepository, AuditLogRepository>();
        services.TryAddScoped<IApplicationSettingsRepository, ApplicationSettingsRepository>();
        services.TryAddScoped<IUnitOfWork, EfUnitOfWork>();
        services.TryAddScoped<IDatabaseInitializer, DatabaseInitializer>();
        services.TryAddScoped<IDbHealthService, SqliteHealthService>();
        services.TryAddSingleton<IDbBackupService, SqliteBackupService>();

        return services;
    }
}
