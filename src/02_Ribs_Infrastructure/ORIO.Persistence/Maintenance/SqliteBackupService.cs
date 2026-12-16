using Microsoft.Data.Sqlite;
using ORIO.Core.Contracts;
using ORIO.Core.Shared;
using ORIO.Persistence.Context;

namespace ORIO.Persistence.Maintenance;

public sealed class SqliteBackupService : IDbBackupService
{
    private readonly PersistenceOptions _options;
    private readonly TimeProvider _timeProvider;

    public SqliteBackupService(PersistenceOptions options, TimeProvider timeProvider)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<AppResult<string>> CreateHotBackupAsync(
        string destinationDirectory,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(destinationDirectory))
        {
            return AppResult<string>.Failure("BACKUP_INVALID_DIR", "Thư mục lưu bản sao lưu không hợp lệ.");
        }

        if (string.IsNullOrWhiteSpace(_options.DatabaseFilePath) || !File.Exists(_options.DatabaseFilePath))
        {
            return AppResult<string>.Failure("BACKUP_SOURCE_MISSING", "Không tìm thấy tệp cơ sở dữ liệu nguồn.");
        }

        try
        {
            Directory.CreateDirectory(destinationDirectory);
            string timestamp = _timeProvider.GetUtcNow().ToString("yyyyMMdd_HHmmss");
            string backupFilePath = Path.Combine(destinationDirectory, $"orio_backup_{timestamp}.db");

            string sourceConnString = new SqliteConnectionStringBuilder
            {
                DataSource = _options.DatabaseFilePath,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            string destConnString = new SqliteConnectionStringBuilder
            {
                DataSource = backupFilePath,
                Mode = SqliteOpenMode.ReadWriteCreate
            }.ToString();

            await using var sourceConnection = new SqliteConnection(sourceConnString);
            await using var destinationConnection = new SqliteConnection(destConnString);

            await sourceConnection.OpenAsync(cancellationToken).ConfigureAwait(false);
            await destinationConnection.OpenAsync(cancellationToken).ConfigureAwait(false);

            sourceConnection.BackupDatabase(destinationConnection);

            await destinationConnection.CloseAsync().ConfigureAwait(false);
            await sourceConnection.CloseAsync().ConfigureAwait(false);
            SqliteConnection.ClearPool(destinationConnection);

            return AppResult<string>.Success(backupFilePath);
        }
        catch (Exception ex) when (ex is IOException or SqliteException or UnauthorizedAccessException)
        {
            return AppResult<string>.Failure("BACKUP_FAILED", $"Sao lưu cơ sở dữ liệu thất bại: {ex.Message}");
        }
    }
}
