using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.ValueObjects;
using ORIO.Core.Services;
using Xunit;

namespace ORIO.Tests.Core;

public sealed class AnalyzerIdentifierAndValidationTests
{
    private readonly IdValidationEngine _validator = new();

    [Fact]
    public void AnalyzerIdentifier_PreservesLeadingZerosAndExactCasing()
    {
        const string rawId = "00012345-AbC";
        var identifier = new AnalyzerIdentifier(rawId);

        Assert.Equal("00012345-AbC", identifier.Value);
        Assert.True(identifier.HasLeadingZero);
        Assert.Equal(12, identifier.Length);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_ReturnsFailure_WhenIdentifierIsEmptyOrWhitespace(string? rawId)
    {
        var profile = new ParserProfile { MinIdLength = 3, MaxIdLength = 20 };
        var result = _validator.Validate(rawId, profile);

        Assert.False(result.IsSuccess);
        Assert.Equal("ID_EMPTY", result.ErrorCode);
    }

    [Fact]
    public void Validate_ReturnsFailure_WhenShorterOrLongerOrInvalidChars()
    {
        var profile = new ParserProfile
        {
            MinIdLength = 6,
            MaxIdLength = 10,
            AllowedCharactersPattern = "^[0-9]+$"
        };

        Assert.Equal("ID_TOO_SHORT", _validator.Validate("00123", profile).ErrorCode);
        Assert.Equal("ID_TOO_LONG", _validator.Validate("00123456789", profile).ErrorCode);
        Assert.Equal("ID_INVALID_FORMAT", _validator.Validate("001234A", profile).ErrorCode);

        var ok = _validator.Validate("00098765", profile);
        Assert.True(ok.IsSuccess);
        Assert.Equal("00098765", ok.Value.Value);
    }
}
