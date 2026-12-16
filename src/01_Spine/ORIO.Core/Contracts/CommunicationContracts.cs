using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;
using ORIO.Core.Shared;

namespace ORIO.Core.Contracts;

public sealed record RawDataChunk(
    Guid DeviceId,
    ReadOnlyMemory<byte> Payload,
    DateTimeOffset ReceivedAtUtc,
    string SourceEndpoint);

public sealed record ComPortInfo(
    string PortName,
    string FriendlyName,
    string? HardwareSignature,
    bool IsCurrentlyInUse);

/// <summary>
/// Hợp đồng giao tiếp phần cứng/mạng CHỈ ĐỌC (Compile-Time Read-Only).
/// Tuyệt đối không khai báo bất kỳ phương thức Write/Send nào.
/// </summary>
public interface ITransportChannel : IAsyncDisposable
{
    Guid DeviceId { get; }
    ConnectionType ConnectionType { get; }
    string EndpointDisplay { get; }
    bool IsOpen { get; }

    Task<AppResult> OpenAsync(CancellationToken cancellationToken);
    IAsyncEnumerable<RawDataChunk> ReadChunksAsync(CancellationToken cancellationToken);
    Task CloseAsync(CancellationToken cancellationToken);
}

public interface ITransportFactory
{
    ITransportChannel CreateChannel(DeviceConfiguration configuration);
}

public interface IComPortScanner
{
    Task<IReadOnlyList<ComPortInfo>> ScanAvailablePortsAsync(CancellationToken cancellationToken);
    Task<bool> IsPortInUseAsync(string portName, CancellationToken cancellationToken);
}
