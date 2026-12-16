using ORIO.Core.Contracts;
using ORIO.Core.Domain.Enums;

namespace ORIO.Protocols.Framing;

public sealed class IdleTimeoutFramer : IFrameExtractor
{
    private readonly TimeSpan _idleGap;
    private readonly int _maxBufferBytes;
    private readonly List<byte> _buffer = [];
    private DateTimeOffset? _lastByteAtUtc;
    private string _lastSourceEndpoint = string.Empty;

    public IdleTimeoutFramer(int idleGapMs = 150, int maxBufferBytes = 65536)
    {
        _idleGap = TimeSpan.FromMilliseconds(Math.Clamp(idleGapMs, 20, 10000));
        _maxBufferBytes = Math.Clamp(maxBufferBytes, 256, 1024 * 1024);
    }

    public FramingMode Mode => FramingMode.IdleTimeout;

    public IReadOnlyList<RawFrame> PushBytes(RawDataChunk chunk)
    {
        List<RawFrame> frames = [];

        if (_lastByteAtUtc.HasValue && _buffer.Count > 0 && (chunk.ReceivedAtUtc - _lastByteAtUtc.Value) >= _idleGap)
        {
            frames.Add(new RawFrame(chunk.DeviceId, _buffer.ToArray(), _lastByteAtUtc.Value, _lastSourceEndpoint));
            _buffer.Clear();
        }

        ReadOnlySpan<byte> incoming = chunk.Payload.Span;
        if (!incoming.IsEmpty)
        {
            if (_buffer.Count + incoming.Length > _maxBufferBytes)
            {
                _buffer.Clear();
            }

            foreach (byte b in incoming)
            {
                _buffer.Add(b);
            }

            _lastByteAtUtc = chunk.ReceivedAtUtc;
            _lastSourceEndpoint = chunk.SourceEndpoint;
        }

        return frames;
    }

    public RawFrame? FlushIfIdle(Guid deviceId, DateTimeOffset nowUtc)
    {
        if (!_lastByteAtUtc.HasValue || _buffer.Count == 0)
        {
            return null;
        }

        if ((nowUtc - _lastByteAtUtc.Value) < _idleGap)
        {
            return null;
        }

        var frame = new RawFrame(deviceId, _buffer.ToArray(), _lastByteAtUtc.Value, _lastSourceEndpoint);
        _buffer.Clear();
        _lastByteAtUtc = null;
        return frame;
    }

    public void Reset()
    {
        _buffer.Clear();
        _lastByteAtUtc = null;
    }
}
