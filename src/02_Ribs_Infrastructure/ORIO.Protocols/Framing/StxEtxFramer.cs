using ORIO.Core.Contracts;
using ORIO.Core.Domain.Enums;

namespace ORIO.Protocols.Framing;

public sealed class StxEtxFramer : IFrameExtractor
{
    private const byte Stx = 0x02;
    private const byte Etx = 0x03;
    private const byte Etb = 0x17;

    private readonly int _maxBufferBytes;
    private readonly List<byte> _buffer = [];
    private bool _inFrame;

    public StxEtxFramer(int maxBufferBytes = 65536)
    {
        _maxBufferBytes = Math.Clamp(maxBufferBytes, 256, 1024 * 1024);
    }

    public FramingMode Mode => FramingMode.StxEtx;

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
            if (b == Stx)
            {
                _buffer.Clear();
                _inFrame = true;
                continue;
            }

            if (!_inFrame)
            {
                continue;
            }

            if (b is Etx or Etb)
            {
                if (_buffer.Count > 0)
                {
                    frames.Add(new RawFrame(chunk.DeviceId, _buffer.ToArray(), chunk.ReceivedAtUtc, chunk.SourceEndpoint));
                }

                _buffer.Clear();
                _inFrame = false;
                continue;
            }

            if (_buffer.Count >= _maxBufferBytes)
            {
                _buffer.Clear();
                _inFrame = false;
                continue;
            }

            _buffer.Add(b);
        }

        return frames;
    }

    public void Reset()
    {
        _buffer.Clear();
        _inFrame = false;
    }
}
