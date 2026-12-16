using ORIO.Core.Contracts;
using ORIO.Core.Domain.Enums;

namespace ORIO.Protocols.Framing;

public sealed class FixedLengthFramer : IFrameExtractor
{
    private readonly int _frameLength;
    private readonly List<byte> _buffer = [];

    public FixedLengthFramer(int frameLength)
    {
        _frameLength = Math.Clamp(frameLength, 4, 65536);
    }

    public FramingMode Mode => FramingMode.FixedLength;

    public IReadOnlyList<RawFrame> PushBytes(RawDataChunk chunk)
    {
        ReadOnlySpan<byte> incoming = chunk.Payload.Span;
        if (incoming.IsEmpty)
        {
            return Array.Empty<RawFrame>();
        }

        List<RawFrame> frames = [];

        foreach (byte b in incoming)
        {
            _buffer.Add(b);
            if (_buffer.Count == _frameLength)
            {
                frames.Add(new RawFrame(chunk.DeviceId, _buffer.ToArray(), chunk.ReceivedAtUtc, chunk.SourceEndpoint));
                _buffer.Clear();
            }
        }

        return frames;
    }

    public void Reset() => _buffer.Clear();
}
