using System.Net.Sockets;
using System.Runtime.CompilerServices;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;
using ORIO.Core.Shared;

namespace ORIO.Communication.Transports;

/// <summary>
/// Kênh đọc thụ động qua TCP Client (dùng cho bộ chuyển đổi Serial-to-TCP hoặc ORIO.Simulator).
/// Tuyệt đối chỉ đọc, không gửi bất kỳ byte nào ngược lại.
/// </summary>
public sealed class TcpClientTransport : ITransportChannel
{
    private readonly DeviceConfiguration _config;
    private readonly TimeProvider _timeProvider;
    private TcpClient? _client;
    private NetworkStream? _stream;

    public TcpClientTransport(DeviceConfiguration config, TimeProvider timeProvider)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public Guid DeviceId => _config.DeviceId;
    public ConnectionType ConnectionType => ConnectionType.SerialToTcpClient;
    public string EndpointDisplay => $"{_config.TcpHost}:{_config.TcpPort}";
    public bool IsOpen => _client is { Connected: true } && _stream is not null;

    public async Task<AppResult> OpenAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_config.TcpHost) || !_config.TcpPort.HasValue || _config.TcpPort.Value is < 1 or > 65535)
        {
            return AppResult.Failure("TCP_CONFIG_INVALID", "Địa chỉ TCP Host hoặc TCP Port không hợp lệ.");
        }

        try
        {
            CloseInternal();
            var client = new TcpClient { NoDelay = true };
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromMilliseconds(Math.Clamp(_config.ReadTimeoutMs, 1000, 10000)));

            await client.ConnectAsync(_config.TcpHost.Trim(), _config.TcpPort.Value, timeoutCts.Token).ConfigureAwait(false);
            _client = client;
            _stream = client.GetStream();

            return AppResult.Success();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            CloseInternal();
            return AppResult.Failure("TCP_TIMEOUT", $"Hết thời gian kết nối tới {EndpointDisplay}.");
        }
        catch (SocketException ex)
        {
            CloseInternal();
            return AppResult.Failure("TCP_CONNECT_ERROR", $"Không thể kết nối tới {EndpointDisplay}: {ex.Message}");
        }
    }

    public async IAsyncEnumerable<RawDataChunk> ReadChunksAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        NetworkStream? stream = _stream;
        if (stream is null)
        {
            yield break;
        }

        byte[] buffer = new byte[4096];

        while (!cancellationToken.IsCancellationRequested)
        {
            int bytesRead;
            try
            {
                bytesRead = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                yield break;
            }

            if (bytesRead == 0)
            {
                // Đầu phát đã đóng kết nối -> thoát để Worker kích hoạt Auto-Reconnect
                yield break;
            }

            byte[] copy = new byte[bytesRead];
            Buffer.BlockCopy(buffer, 0, copy, 0, bytesRead);

            yield return new RawDataChunk(
                _config.DeviceId,
                copy,
                _timeProvider.GetUtcNow(),
                EndpointDisplay);
        }
    }

    public Task CloseAsync(CancellationToken cancellationToken)
    {
        CloseInternal();
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        CloseInternal();
        return ValueTask.CompletedTask;
    }

    private void CloseInternal()
    {
        _stream?.Dispose();
        _stream = null;
        _client?.Dispose();
        _client = null;
    }
}
