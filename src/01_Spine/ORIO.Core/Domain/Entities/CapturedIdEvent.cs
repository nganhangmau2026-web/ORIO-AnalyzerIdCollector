using ORIO.Core.Domain.Enums;

namespace ORIO.Core.Domain.Entities;

public sealed class CapturedIdEvent
{
    public long EventId { get; set; }
    public Guid DeviceId { get; set; }
    public string DeviceCode { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;

    public IdentifierType IdentifierType { get; set; } = IdentifierType.SampleId;
    public string IdentifierValue { get; set; } = string.Empty;

    public DateTimeOffset ReceivedAtUtc { get; set; }
    public DateTimeOffset? InstrumentTimestampUtc { get; set; }

    public ParseStatus ParseStatus { get; set; } = ParseStatus.Success;
    public DuplicateStatus DuplicateStatus { get; set; } = DuplicateStatus.Unique;

    public string SourceConnection { get; set; } = string.Empty;
    public string MessageHash { get; set; } = string.Empty;
}
