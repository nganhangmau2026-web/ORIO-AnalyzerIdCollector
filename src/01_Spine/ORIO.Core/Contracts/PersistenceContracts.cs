using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;
using ORIO.Core.Shared;

namespace ORIO.Core.Contracts;

public sealed record IdEventFilter(
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null,
    Guid? DeviceId = null,
    string? SearchIdentifier = null,
    ParseStatus? ParseStatus = null,
    DuplicateStatus? DuplicateStatus = null,
    int Skip = 0,
    int Take = 200);

public sealed record HourlyIdMetric(
    int HourOfDay,
    int TotalCount,
    int UniqueCount,
    int DuplicateCount,
    int UnparsedCount);

public sealed record DatabaseHealthReport(
    bool IsHealthy,
    string IntegrityResult,
    string JournalMode,
    long DatabaseSizeBytes,
    string DatabasePath,
    int TotalDevices,
    long TotalCapturedEvents);

public interface IDeviceRepository
{
    Task<IReadOnlyList<DeviceConfiguration>> GetAllAsync(CancellationToken cancellationToken);
    Task<DeviceConfiguration?> GetByIdAsync(Guid deviceId, CancellationToken cancellationToken);
    Task<bool> ExistsDeviceCodeAsync(string deviceCode, Guid? excludeDeviceId, CancellationToken cancellationToken);
    Task AddAsync(DeviceConfiguration device, CancellationToken cancellationToken);
    Task UpdateAsync(DeviceConfiguration device, CancellationToken cancellationToken);
    Task DeleteAsync(Guid deviceId, CancellationToken cancellationToken);
}

public interface IParserProfileRepository
{
    Task<IReadOnlyList<ParserProfile>> GetAllAsync(CancellationToken cancellationToken);
    Task<ParserProfile?> GetByIdAsync(Guid profileId, CancellationToken cancellationToken);
    Task UpsertAsync(ParserProfile profile, CancellationToken cancellationToken);
}

public interface IIdEventRepository
{
    Task AddAsync(CapturedIdEvent idEvent, CancellationToken cancellationToken);
    Task<DateTimeOffset?> GetLatestReceivedTimeAsync(
        Guid deviceId,
        string identifierValue,
        IdentifierType identifierType,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<CapturedIdEvent>> QueryAsync(IdEventFilter filter, CancellationToken cancellationToken);
    Task<CapturedIdEvent?> GetByEventIdAsync(long eventId, CancellationToken cancellationToken);
    Task<IReadOnlyList<HourlyIdMetric>> GetHourlyMetricsAsync(DateOnly utcDate, CancellationToken cancellationToken);
}

public interface IConnectionLogRepository
{
    Task AddAsync(DeviceConnectionLog log, CancellationToken cancellationToken);
    Task<IReadOnlyList<DeviceConnectionLog>> GetRecentAsync(Guid? deviceId, int take, CancellationToken cancellationToken);
}

public interface IAuditLogRepository
{
    Task AddAsync(AuditLogEntry entry, CancellationToken cancellationToken);
    Task<IReadOnlyList<AuditLogEntry>> GetRecentAsync(int take, CancellationToken cancellationToken);
}

public interface IApplicationSettingsRepository
{
    Task<string?> GetValueJsonAsync(string key, CancellationToken cancellationToken);
    Task SetValueJsonAsync(string key, string valueJson, CancellationToken cancellationToken);
}

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IDbBackupService
{
    Task<AppResult<string>> CreateHotBackupAsync(string destinationDirectory, CancellationToken cancellationToken);
}

public interface IDbHealthService
{
    Task<DatabaseHealthReport> InspectHealthAsync(CancellationToken cancellationToken);
}

public interface IEventBus
{
    void Publish<TEvent>(TEvent domainEvent) where TEvent : class;
    IDisposable Subscribe<TEvent>(Action<TEvent> handler) where TEvent : class;
}
