using System.IO.Ports;
using System.Runtime.CompilerServices;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;
using ORIO.Core.Shared;

namespace ORIO.Communication.Transports;

/// <summary>
/// Kênh đọc Serial COM thụ động 100% (Read-Only).
/// Tuyệt đối không có bất kỳ lệnh ghi hay truy vấn nào xuống cổng COM.
/// </summary>
public sealed class DirectSerialTransport : ITransportChannel
{
    private readonly DeviceConfiguration _config;
    private readonly TimeProvider _timeProvider;
    private SerialPort? _serialPort;

    public DirectSerialTransport(DeviceConfiguration config, TimeProvider timeProvider)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public Guid DeviceId => _config.DeviceId;
    public ConnectionType ConnectionType => _config.ConnectionType;
    public string EndpointDisplay => $"{_config.PortName} ({_config.BaudRate} bps)";
    public bool IsOpen => _serialPort is { IsOpen: true };

    public Task<AppResult> OpenAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(_config.PortName))
        {
            return Task.FromResult(AppResult.Failure("PORT_EMPTY", "Chưa cấu hình tên cổng COM cho thiết bị."));
        }

        try
        {
            CloseInternal();

            var port = new SerialPort
            {
                PortName = _config.PortName.Trim().ToUpperInvariant(),
                BaudRate = _config.BaudRate,
                DataBits = _config.DataBits,
                Parity = ParseEnum(_config.Parity, Parity.None),
                StopBits = ParseEnum(_config.StopBits, StopBits.One),
                Handshake = ParseEnum(_config.Handshake, Handshake.None),
                DtrEnable = _config.DtrEnable,
                RtsEnable = _config.RtsEnable,
                ReadTimeout = Math.Clamp(_config.ReadTimeoutMs, 100, 30000),
                ReadBufferSize = 65536
            };

            port.Open();
            _serialPort = port;

            return Task.FromResult(AppResult.Success());
        }
        catch (UnauthorizedAccessException)
        {
            CloseInternal();
            return Task.FromResult(AppResult.Failure(
                "PORT_CONFLICT",
                $"Cổng {_config.PortName} đang bị phần mềm khác (như phần mềm trung gian) chiếm dụng độc quyền. " +
                "Vui lòng dùng cáp chia RS232 thụ động (Hardware Tap), Serial Bridge hoặc bộ chuyển Serial-to-TCP."));
        }
        catch (FileNotFoundException)
        {
            CloseInternal();
            return Task.FromResult(AppResult.Failure(
                "PORT_NOT_FOUND",
                $"Không tìm thấy cổng {_config.PortName} trên Windows (cáp có thể đã rút hoặc Windows đổi số COM)."));
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or ArgumentException)
        {
            CloseInternal();
            return Task.FromResult(AppResult.Failure("PORT_OPEN_ERROR", $"Lỗi mở cổng {_config.PortName}: {ex.Message}"));
        }
    }

    public async IAsyncEnumerable<RawDataChunk> ReadChunksAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        SerialPort? port = _serialPort;
        if (port is null || !port.IsOpen)
        {
            yield break;
        }

        byte[] buffer = new byte[4096];
        Stream baseStream = port.BaseStream;

        while (!cancellationToken.IsCancellationRequested && port.IsOpen)
        {
            int bytesRead;
            try
            {
                bytesRead = await baseStream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                yield break;
            }
            catch (TimeoutException)
            {
                continue;
            }

            if (bytesRead <= 0)
            {
                await Task.Delay(25, cancellationToken).ConfigureAwait(false);
                continue;
            }

            byte[] copy = new byte[bytesRead];
            Buffer.BlockCopy(buffer, 0, copy, 0, bytesRead);

            yield return new RawDataChunk(
                _config.DeviceId,
                copy,
                _timeProvider.GetUtcNow(),
                _config.PortName);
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
        if (_serialPort is null)
        {
            return;
        }

        try
        {
            if (_serialPort.IsOpen)
            {
                _serialPort.Close();
            }
        }
        catch (IOException)
        {
        }
        finally
        {
            _serialPort.Dispose();
            _serialPort = null;
        }
    }

    private static TEnum ParseEnum<TEnum>(string? value, TEnum fallback) where TEnum : struct, Enum
    {
        return !string.IsNullOrWhiteSpace(value) && Enum.TryParse(value.Trim(), ignoreCase: true, out TEnum parsed)
            ? parsed
            : fallback;
    }
}
