using ORIO.Core.Domain.Enums;

namespace ORIO.Core.Domain.Entities;

public sealed class ParserProfile
{
    public Guid ProfileId { get; set; } = Guid.NewGuid();
    public string ProfileName { get; set; } = string.Empty;
    public string ParserKey { get; set; } = "UNCONFIGURED";
    public FramingMode FramingMode { get; set; } = FramingMode.CrLf;

    public string FrameConfigJson { get; set; } = "{}";
    public string ExtractionRulesJson { get; set; } = "{}";

    public int MinIdLength { get; set; } = 3;
    public int MaxIdLength { get; set; } = 32;
    public string? AllowedCharactersPattern { get; set; } = "^[A-Za-z0-9\\-_\\.]+$";

    public bool IsVerifiedForProduction { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
