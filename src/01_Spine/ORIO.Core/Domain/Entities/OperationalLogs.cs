using ORIO.Core.Domain.Enums;

namespace ORIO.Core.Domain.Entities;

public sealed class DeviceConnectionLog
{
    public long LogId { get; set; }
    public Guid DeviceId { get; set; }
    public string DeviceCode { get; set; } = string.Empty;
    public ConnectionEventType EventType { get; set; }
    public LogSeverity Severity { get; set; } = LogSeverity.Info;
    public DateTimeOffset OccurredAtUtc { get; set; }
    public string? ErrorCode { get; set; }
    public string Details { get; set; } = string.Empty;
}

public sealed class AuditLogEntry
{
    public long AuditId { get; set; }
    public string ActorName { get; set; } = "System";
    public string ActionType { get; set; } = string.Empty;
    public string TargetEntity { get; set; } = string.Empty;
    public string ChangeSummaryJson { get; set; } = "{}";
    public DateTimeOffset OccurredAtUtc { get; set; }
}

public sealed class ApplicationSetting
{
    public string Key { get; set; } = string.Empty;
    public string ValueJson { get; set; } = "{}";
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
