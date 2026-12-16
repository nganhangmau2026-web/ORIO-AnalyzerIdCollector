using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ORIO.Core.Contracts;
using ORIO.Persistence.Context;

namespace ORIO.Persistence.Maintenance;

public sealed class SqliteHealthService : IDbHealthService
{
    private readonly OrioDbContext _dbContext;
    private readonly PersistenceOptions _options;

    public SqliteHealthService(OrioDbContext dbContext, PersistenceOptions options)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public async Task<DatabaseHealthReport> InspectHealthAsync(CancellationToken cancellationToken)
    {
        string quickCheck = "unknown";
        string journalMode = "unknown";

        string connString = new SqliteConnectionStringBuilder
        {
            DataSource = _options.DatabaseFilePath,
            Mode = SqliteOpenMode.ReadOnly
        }.ToString();

        if (File.Exists(_options.DatabaseFilePath))
        {
            await using var conn = new SqliteConnection(connString);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);

            await using (SqliteCommand checkCmd = conn.CreateCommand())
            {
                checkCmd.CommandText = "PRAGMA quick_check;";
                quickCheck = (await checkCmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false))?.ToString() ?? "unknown";
            }

            await using (SqliteCommand walCmd = conn.CreateCommand())
            {
                walCmd.CommandText = "PRAGMA journal_mode;";
                journalMode = (await walCmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false))?.ToString() ?? "unknown";
            }

            await conn.CloseAsync().ConfigureAwait(false);
            SqliteConnection.ClearPool(conn);
        }

        int totalDevices = await _dbContext.Devices.AsNoTracking().CountAsync(cancellationToken).ConfigureAwait(false);
        long totalEvents = await _dbContext.CapturedIdEvents.AsNoTracking().LongCountAsync(cancellationToken).ConfigureAwait(false);
        long sizeBytes = File.Exists(_options.DatabaseFilePath) ? new FileInfo(_options.DatabaseFilePath).Length : 0;

        bool isHealthy = string.Equals(quickCheck, "ok", StringComparison.OrdinalIgnoreCase);

        return new DatabaseHealthReport(
            IsHealthy: isHealthy,
            IntegrityResult: quickCheck,
            JournalMode: journalMode,
            DatabaseSizeBytes: sizeBytes,
            DatabasePath: _options.DatabaseFilePath,
            TotalDevices: totalDevices,
            TotalCapturedEvents: totalEvents);
    }
}
