using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;

namespace ORIO.Protocols.Parsers;

public sealed class UnconfiguredParser : IProtocolParser
{
    public const string Key = "UNCONFIGURED";
    public string ParserKey => Key;

    public ProtocolParseOutcome Parse(
        RawFrame frame,
        ParserProfile profile,
        IdentifierType targetIdentifierType)
    {
        return new ProtocolParseOutcome(
            ParseStatus.NeedsConfiguration,
            Array.Empty<ExtractedIdentifierCandidate>(),
            "Thiết bị chưa được gán Parser Profile đã kiểm chứng.");
    }
}
