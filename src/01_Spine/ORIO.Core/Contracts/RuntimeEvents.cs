using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;

namespace ORIO.Core.Contracts;

public sealed record DeviceStatusChangedEvent(
    Guid DeviceId,
    string DeviceCode,
    DeviceStatus Status,
    string StatusNote,
    DateTimeOffset OccurredAtUtc);

public sealed record IdCapturedDomainEvent(
    CapturedIdEvent CapturedEvent);

public sealed record DiagnosticFrameCapturedEvent(
    Guid DeviceId,
    string DeviceCode,
    string SourceEndpoint,
    byte[] RawBytes,
    DateTimeOffset CapturedAtUtc);
