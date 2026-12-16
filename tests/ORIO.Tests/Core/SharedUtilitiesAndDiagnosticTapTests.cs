using System.Text;
using Microsoft.Extensions.Time.Testing;
using ORIO.Core.Services;
using ORIO.Core.Shared;
using Xunit;

namespace ORIO.Tests.Core;

public sealed class SharedUtilitiesAndDiagnosticTapTests
{
    [Fact]
    public void HashUtility_ProducesConsistentSha256()
    {
        string h1 = HashUtility.ComputeSha256Hex("SAMPLE-00123");
        string h2 = HashUtility.ComputeSha256Hex(Encoding.UTF8.GetBytes("SAMPLE-00123"));
        Assert.Equal(64, h1.Length);
        Assert.Equal(h1, h2);
    }

    [Theory]
    [InlineData("00123456", 2, 2, "00****56")]
    [InlineData("1234", 2, 2, "****")]
    [InlineData("", 2, 2, "")]
    public void IdMaskingUtility_MasksSafely(string input, int prefix, int suffix, string expected)
    {
        Assert.Equal(expected, IdMaskingUtility.Mask(input, prefix, suffix));
    }

    [Fact]
    public void DiagnosticTapService_Enforces50FrameLimitAnd10MinExpiration()
    {
        var start = new DateTimeOffset(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);
        var fakeTime = new FakeTimeProvider(start);
        var tap = new DiagnosticTapService(fakeTime);
        Guid deviceId = Guid.NewGuid();

        tap.EnableForDevice(deviceId);
        for (int i = 0; i < 65; i++)
        {
            tap.RecordFrameIfEnabled(deviceId, "COM3", Encoding.ASCII.GetBytes($"F-{i:D3}"));
        }

        IReadOnlyList<DiagnosticFrameRecord> frames = tap.GetRecentFrames(deviceId);
        Assert.Equal(50, frames.Count);
        Assert.Equal("F-015", Encoding.ASCII.GetString(frames[0].RawBytes));
        Assert.Equal("F-064", Encoding.ASCII.GetString(frames[^1].RawBytes));

        fakeTime.Advance(TimeSpan.FromMinutes(11));
        Assert.False(tap.IsEnabledForDevice(deviceId));
        Assert.Empty(tap.GetRecentFrames(deviceId));
    }
}
