using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;
using ORIO.Core.Shared;

namespace ORIO.Communication.Transports;

/// <summary>
/// Kênh lắng nghe thụ động TCP Server (khi Serial Server chủ động đẩy dữ liệu tới ORIO).
/// Tuyệt đối chỉ đọc, không gửi bất kỳ byte nào ngược lại.
/// </summary>
public sealed class TcpServerTransport : ITransportChannel
{
    private readonly DeviceConfiguration _config;
    private readonly TimeProvider _timeProvider;
    private TcpListener? _listener;
    private bool _isListening;

    public TcpServerTransport(DeviceConfiguration config, TimeProvider timeProvider)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public Guid DeviceId => _config.DeviceId;
    public ConnectionType ConnectionType => ConnectionType.SerialToTcpServer;
    public string EndpointDisplay => $"Listen {(string.IsNullOrWhiteSpace(_config.TcpHost) ? "0.0.0.0" : _config.TcpHost)}:{_config.TcpPort}";
    public bool IsOpen => _isListening;

    public Task<AppResult> OpenAsync(CancellationToken cancellationToken)
    {
        if (!_config.TcpPort.HasValue || _config.TcpPort.Value is < 1 or > 65535)
        {
            return Task.FromResult(AppResult.Failure("TCP_PORT_INVALID", "Cổng lắng nghe TCP không hợp lệ (1–65535)."));
        }

        try
        {
            CloseInternal();
            IPAddress bindAddress = IPAddress.Any;
            if (!string.IsNullOrWhiteSpace(_config.TcpHost) && IPAddress.TryParse(_config.TcpHost.Trim(), out IPAddress? parsed))
            {
                bindAddress = parsed;
            }

            _listener = new TcpListener(bindAddress, _config.TcpPort.Value);
            _listener.Start();
            _isListening = true;
            return Task.FromResult(AppResult.Success());
        }
        catch (SocketException ex)
        {
            CloseInternal();
            return Task.FromResult(AppResult.Failure("TCP_LISTEN_ERROR", $"Không thể mở cổng lắng nghe {EndpointDisplay}: {ex.Message}"));
        }
    }

    public async IAsyncEnumerable<RawDataChunk> ReadChunksAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        TcpListener? listener = _listener;
        if (listener is null || !_isListening)
        {
            yield break;
        }

        byte[] buffer = new byte[4096];

        while (!cancellationToken.IsCancellationRequested && _isListening)
        {
            using TcpClient client = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
            await using NetworkStream stream = client.GetStream();
            string remoteEndpoint = client.Client.RemoteEndPoint?.ToString() ?? EndpointDisplay;

            while (!cancellationToken.IsCancellationRequested)
            {
                int bytesRead = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false);
                if (bytesRead == 0)
                {
                    break;
                }

                byte[] copy = new byte[bytesRead];
                Buffer.BlockCopy(buffer, 0, copy, 0, bytesRead);

                yield return new RawDataChunk(
                    _config.DeviceId,
                    copy,
                    _timeProvider.GetUtcNow(),
                    remoteEndpoint);
            }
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
        _isListening = false;
        try
        {
            _listener?.Stop();
        }
        catch (SocketException)
        {
        }
        finally
        {
            _listener = null;
        }
    }
}
