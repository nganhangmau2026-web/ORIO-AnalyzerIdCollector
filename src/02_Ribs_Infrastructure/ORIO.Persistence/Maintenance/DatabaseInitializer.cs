using Microsoft.EntityFrameworkCore;
using ORIO.Persistence.Context;

namespace ORIO.Persistence.Maintenance;

public interface IDatabaseInitializer
{
    Task InitializeAsync(CancellationToken cancellationToken);
}

public sealed class DatabaseInitializer : IDatabaseInitializer
{
    private readonly OrioDbContext _dbContext;
    private readonly PersistenceOptions _options;

    public DatabaseInitializer(OrioDbContext dbContext, PersistenceOptions options)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(_options.DatabaseFilePath))
        {
            string? directory = Path.GetDirectoryName(_options.DatabaseFilePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }

        await _dbContext.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false);
        await _dbContext.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", cancellationToken).ConfigureAwait(false);
    }
}
