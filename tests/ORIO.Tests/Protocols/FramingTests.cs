using System.Text;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Enums;
using ORIO.Protocols.Diagnostics;
using ORIO.Protocols.Framing;
using Xunit;

namespace ORIO.Tests.Protocols;

public sealed class FramingTests
{
    [Fact]
    public void StxEtxFramer_HandlesFragmentedChunksAndMultipleCoalescedFrames()
    {
        Guid deviceId = Guid.NewGuid();
        var framer = new StxEtxFramer();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        byte[] full = [0x02, .. Encoding.ASCII.GetBytes("3O|1|00012345"), 0x03, 0x02, .. Encoding.ASCII.GetBytes("3O|1|00012346"), 0x03];

        // Đẩy từng đoạn nhỏ 4 byte
        List<RawFrame> extracted = [];
        for (int i = 0; i < full.Length; i += 4)
        {
            int len = Math.Min(4, full.Length - i);
            byte[] part = full[i..(i + len)];
            extracted.AddRange(framer.PushBytes(new RawDataChunk(deviceId, part, now, "COM3")));
        }

        Assert.Equal(2, extracted.Count);
        Assert.Equal("3O|1|00012345", Encoding.ASCII.GetString(extracted[0].FrameBytes.Span));
        Assert.Equal("3O|1|00012346", Encoding.ASCII.GetString(extracted[1].FrameBytes.Span));
    }

    [Fact]
    public void DelimiterFramer_ExtractsMultipleCrLfFramesFromSingleChunk()
    {
        Guid deviceId = Guid.NewGuid();
        var factory = new FrameExtractorFactory();
        IFrameExtractor framer = factory.Create(deviceId, FramingMode.CrLf, "{}");

        byte[] payload = Encoding.ASCII.GetBytes("SID=0001
SID=0002
SID=0003
");
        IReadOnlyList<RawFrame> frames = framer.PushBytes(new RawDataChunk(deviceId, payload, DateTimeOffset.UtcNow, "TCP"));

        Assert.Equal(3, frames.Count);
        Assert.Equal("SID=0002", Encoding.ASCII.GetString(frames[1].FrameBytes.Span));
    }

    [Fact]
    public void AutoFramingAdvisor_DetectsStxEtxAndFormatsHexAscii()
    {
        byte[] sample = [0x02, .. Encoding.ASCII.GetBytes("1H|\^&"), 0x03];
        FramingRecommendation rec = AutoFramingAdvisor.Analyze(sample);
        FormattedDiagnosticPacket formatted = HexAsciiFormatter.Format(sample);

        Assert.Equal(FramingMode.StxEtx, rec.SuggestedMode);
        Assert.Contains("<STX>", formatted.AnnotatedAscii);
        Assert.Contains("<ETX>", formatted.AnnotatedAscii);
        Assert.StartsWith("02 ", formatted.HexDump);
    }
}
