using Microsoft.EntityFrameworkCore;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Persistence.Context;

namespace ORIO.Persistence.Repositories;

public sealed class ConnectionLogRepository : IConnectionLogRepository
{
    private readonly OrioDbContext _dbContext;

    public ConnectionLogRepository(OrioDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task AddAsync(DeviceConnectionLog log, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(log);
        await _dbContext.DeviceConnectionLogs.AddAsync(log, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<DeviceConnectionLog>> GetRecentAsync(
        Guid? deviceId,
        int take,
        CancellationToken cancellationToken)
    {
        int clampedTake = Math.Clamp(take, 1, 2000);
        IQueryable<DeviceConnectionLog> query = _dbContext.DeviceConnectionLogs.AsNoTracking();

        if (deviceId.HasValue)
        {
            Guid targetId = deviceId.Value;
            query = query.Where(x => x.DeviceId == targetId);
        }

        return await query
            .OrderByDescending(x => x.OccurredAtUtc)
            .ThenByDescending(x => x.LogId)
            .Take(clampedTake)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}

public sealed class AuditLogRepository : IAuditLogRepository
{
    private readonly OrioDbContext _dbContext;

    public AuditLogRepository(OrioDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task AddAsync(AuditLogEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);
        await _dbContext.AuditLogs.AddAsync(entry, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<AuditLogEntry>> GetRecentAsync(int take, CancellationToken cancellationToken)
    {
        int clampedTake = Math.Clamp(take, 1, 2000);
        return await _dbContext.AuditLogs
            .AsNoTracking()
            .OrderByDescending(x => x.OccurredAtUtc)
            .ThenByDescending(x => x.AuditId)
            .Take(clampedTake)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}

public sealed class ApplicationSettingsRepository : IApplicationSettingsRepository
{
    private readonly OrioDbContext _dbContext;
    private readonly TimeProvider _timeProvider;

    public ApplicationSettingsRepository(OrioDbContext dbContext, TimeProvider timeProvider)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<string?> GetValueJsonAsync(string key, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return await _dbContext.ApplicationSettings
            .AsNoTracking()
            .Where(s => s.Key == key)
            .Select(s => s.ValueJson)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task SetValueJsonAsync(string key, string valueJson, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(valueJson);

        ApplicationSetting? existing = await _dbContext.ApplicationSettings
            .FirstOrDefaultAsync(s => s.Key == key, cancellationToken)
            .ConfigureAwait(false);

        DateTimeOffset nowUtc = _timeProvider.GetUtcNow();

        if (existing is null)
        {
            await _dbContext.ApplicationSettings.AddAsync(
                new ApplicationSetting
                {
                    Key = key,
                    ValueJson = valueJson,
                    UpdatedAtUtc = nowUtc
                },
                cancellationToken).ConfigureAwait(false);
            return;
        }

        existing.ValueJson = valueJson;
        existing.UpdatedAtUtc = nowUtc;
    }
}

public sealed class EfUnitOfWork : IUnitOfWork
{
    private readonly OrioDbContext _dbContext;

    public EfUnitOfWork(OrioDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken) =>
        _dbContext.SaveChangesAsync(cancellationToken);
}
