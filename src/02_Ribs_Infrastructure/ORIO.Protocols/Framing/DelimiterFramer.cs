using System.Text;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Enums;

namespace ORIO.Protocols.Framing;

public sealed class DelimiterFramer : IFrameExtractor
{
    private readonly byte[] _delimiter;
    private readonly int _maxBufferBytes;
    private readonly List<byte> _buffer = [];

    public DelimiterFramer(FramingMode mode, byte[] delimiter, int maxBufferBytes = 65536)
    {
        if (delimiter is null || delimiter.Length == 0)
        {
            throw new ArgumentException("Ký tự phân tách khung không được rỗng.", nameof(delimiter));
        }

        Mode = mode;
        _delimiter = delimiter;
        _maxBufferBytes = Math.Clamp(maxBufferBytes, 256, 1024 * 1024);
    }

    public FramingMode Mode { get; }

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
            if (_buffer.Count >= _maxBufferBytes)
            {
                _buffer.Clear();
            }

            _buffer.Add(b);

            if (EndsWithDelimiter())
            {
                int payloadLen = _buffer.Count - _delimiter.Length;
                if (payloadLen > 0)
                {
                    byte[] frameBytes = _buffer.GetRange(0, payloadLen).ToArray();
                    frames.Add(new RawFrame(chunk.DeviceId, frameBytes, chunk.ReceivedAtUtc, chunk.SourceEndpoint));
                }

                _buffer.Clear();
            }
        }

        return frames;
    }

    public void Reset() => _buffer.Clear();

    private bool EndsWithDelimiter()
    {
        if (_buffer.Count < _delimiter.Length)
        {
            return false;
        }

        int startIndex = _buffer.Count - _delimiter.Length;
        for (int i = 0; i < _delimiter.Length; i++)
        {
            if (_buffer[startIndex + i] != _delimiter[i])
            {
                return false;
            }
        }

        return true;
    }

    public static byte[] ResolveCustomDelimiter(string? customText)
    {
        if (string.IsNullOrEmpty(customText))
        {
            return [(byte)'\r', (byte)'\n'];
        }

        string unescaped = customText
            .Replace("\\r", "\r", StringComparison.Ordinal)
            .Replace("\\n", "\n", StringComparison.Ordinal)
            .Replace("\\t", "\t", StringComparison.Ordinal);

        return Encoding.ASCII.GetBytes(unescaped);
    }
}
