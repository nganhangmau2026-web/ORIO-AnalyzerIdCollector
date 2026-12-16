using ORIO.Core.Services;
using Xunit;

namespace ORIO.Tests.Core;

public sealed class ReconciliationServiceTests
{
    [Fact]
    public void Compare_DetectsMatched_Missing_AndExtra_PreservingLeadingZeros()
    {
        var service = new ReconciliationService();
        string[] middlewareIds = ["00010001", "00010002", "00010003"];
        string[] orioIds = ["00010001", "00010002", "00010099"];

        ReconciliationResult result = service.Compare(middlewareIds, orioIds);

        Assert.Equal(new[] { "00010001", "00010002" }, result.MatchedIds);
        Assert.Equal("00010003", Assert.Single(result.MissingInOrio));
        Assert.Equal("00010099", Assert.Single(result.ExtraInOrio));
        Assert.Equal(66.67, result.MatchRatePercent);
    }
}
