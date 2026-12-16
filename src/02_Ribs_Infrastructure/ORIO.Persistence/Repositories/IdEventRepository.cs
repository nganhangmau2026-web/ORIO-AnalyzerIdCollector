using Microsoft.EntityFrameworkCore;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;
using ORIO.Persistence.Context;

namespace ORIO.Persistence.Repositories;

public sealed class IdEventRepository : IIdEventRepository
{
    private readonly OrioDbContext _dbContext;

    public IdEventRepository(OrioDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task AddAsync(CapturedIdEvent idEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(idEvent);
        await _dbContext.CapturedIdEvents.AddAsync(idEvent, cancellationToken).ConfigureAwait(false);
    }

    public async Task<DateTimeOffset?> GetLatestReceivedTimeAsync(
        Guid deviceId,
        string identifierValue,
        IdentifierType identifierType,
        CancellationToken cancellationToken)
    {
        return await _dbContext.CapturedIdEvents
            .AsNoTracking()
            .Where(e => e.DeviceId == deviceId
                     && e.IdentifierValue == identifierValue
                     && e.IdentifierType == identifierType)
            .OrderByDescending(e => e.ReceivedAtUtc)
            .Select(e => (DateTimeOffset?)e.ReceivedAtUtc)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<CapturedIdEvent>> QueryAsync(
        IdEventFilter filter,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);

        IQueryable<CapturedIdEvent> query = _dbContext.CapturedIdEvents.AsNoTracking();

        if (filter.FromUtc.HasValue)
        {
            DateTimeOffset fromUtc = filter.FromUtc.Value;
            query = query.Where(e => e.ReceivedAtUtc >= fromUtc);
        }

        if (filter.ToUtc.HasValue)
        {
            DateTimeOffset toUtc = filter.ToUtc.Value;
            query = query.Where(e => e.ReceivedAtUtc <= toUtc);
        }

        if (filter.DeviceId.HasValue)
        {
            Guid deviceId = filter.DeviceId.Value;
            query = query.Where(e => e.DeviceId == deviceId);
        }

        if (!string.IsNullOrWhiteSpace(filter.SearchIdentifier))
        {
            string pattern = $"%{filter.SearchIdentifier.Trim()}%";
            query = query.Where(e => EF.Functions.Like(e.IdentifierValue, pattern));
        }

        if (filter.ParseStatus.HasValue)
        {
            ParseStatus status = filter.ParseStatus.Value;
            query = query.Where(e => e.ParseStatus == status);
        }

        if (filter.DuplicateStatus.HasValue)
        {
            DuplicateStatus dupStatus = filter.DuplicateStatus.Value;
            query = query.Where(e => e.DuplicateStatus == dupStatus);
        }

        int skip = Math.Max(0, filter.Skip);
        int take = Math.Clamp(filter.Take, 1, 5000);

        return await query
            .OrderByDescending(e => e.ReceivedAtUtc)
            .ThenByDescending(e => e.EventId)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<CapturedIdEvent?> GetByEventIdAsync(long eventId, CancellationToken cancellationToken)
    {
        return await _dbContext.CapturedIdEvents
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.EventId == eventId, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<HourlyIdMetric>> GetHourlyMetricsAsync(
        DateOnly utcDate,
        CancellationToken cancellationToken)
    {
        DateTimeOffset startUtc = new(utcDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        DateTimeOffset endUtc = startUtc.AddDays(1);

        var dayEvents = await _dbContext.CapturedIdEvents
            .AsNoTracking()
            .Where(e => e.ReceivedAtUtc >= startUtc && e.ReceivedAtUtc < endUtc)
            .Select(e => new { e.ReceivedAtUtc, e.ParseStatus, e.DuplicateStatus })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return dayEvents
            .GroupBy(e => e.ReceivedAtUtc.UtcDateTime.Hour)
            .OrderBy(g => g.Key)
            .Select(g => new HourlyIdMetric(
                HourOfDay: g.Key,
                TotalCount: g.Count(),
                UniqueCount: g.Count(x => x.ParseStatus == ParseStatus.Success && x.DuplicateStatus == DuplicateStatus.Unique),
                DuplicateCount: g.Count(x => x.DuplicateStatus == DuplicateStatus.DuplicateInWindow),
                UnparsedCount: g.Count(x => x.ParseStatus != ParseStatus.Success)))
            .ToList();
    }
}
