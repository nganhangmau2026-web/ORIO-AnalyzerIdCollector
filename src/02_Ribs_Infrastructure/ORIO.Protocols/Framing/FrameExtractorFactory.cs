using System.Text.Json;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Enums;

namespace ORIO.Protocols.Framing;

public sealed class FrameExtractorFactory : IFrameExtractorFactory
{
    public IFrameExtractor Create(Guid deviceId, FramingMode mode, string frameConfigJson)
    {
        FrameConfig config = ParseConfig(frameConfigJson);

        return mode switch
        {
            FramingMode.Cr => new DelimiterFramer(FramingMode.Cr, [(byte)'\r'], config.MaxBufferBytes),
            FramingMode.Lf => new DelimiterFramer(FramingMode.Lf, [(byte)'\n'], config.MaxBufferBytes),
            FramingMode.CrLf => new DelimiterFramer(FramingMode.CrLf, [(byte)'\r', (byte)'\n'], config.MaxBufferBytes),
            FramingMode.StxEtx => new StxEtxFramer(config.MaxBufferBytes),
            FramingMode.FixedLength => new FixedLengthFramer(config.FixedLength),
            FramingMode.IdleTimeout => new IdleTimeoutFramer(config.IdleGapMs, config.MaxBufferBytes),
            FramingMode.Custom => new DelimiterFramer(
                FramingMode.Custom,
                DelimiterFramer.ResolveCustomDelimiter(config.CustomDelimiter),
                config.MaxBufferBytes),
            _ => new DelimiterFramer(FramingMode.CrLf, [(byte)'\r', (byte)'\n'], config.MaxBufferBytes)
        };
    }

    private static FrameConfig ParseConfig(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new FrameConfig();
        }

        try
        {
            return JsonSerializer.Deserialize<FrameConfig>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? new FrameConfig();
        }
        catch (JsonException)
        {
            return new FrameConfig();
        }
    }

    private sealed class FrameConfig
    {
        public int MaxBufferBytes { get; set; } = 65536;
        public int FixedLength { get; set; } = 64;
        public int IdleGapMs { get; set; } = 150;
        public string? CustomDelimiter { get; set; }
    }
}
