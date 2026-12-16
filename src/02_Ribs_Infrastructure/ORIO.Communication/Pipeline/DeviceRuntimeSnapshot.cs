using ORIO.Core.Domain.Enums;

namespace ORIO.Communication.Pipeline;

public sealed record DeviceRuntimeSnapshot(
    Guid DeviceId,
    string DeviceCode,
    string DeviceName,
    ConnectionType ConnectionType,
    string EndpointDisplay,
    int BaudRate,
    DeviceStatus Status,
    string StatusNote,
    long ChunksReceived,
    long FramesExtracted,
    long ValidIdsCount,
    long DuplicateIdsCount,
    long UnparsedOrErrorCount,
    DateTimeOffset? LastReceivedAtUtc,
    string? LastCapturedId);
