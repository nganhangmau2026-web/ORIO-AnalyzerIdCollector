using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;

namespace ORIO.Core.Contracts;

public sealed record RawFrame(
    Guid DeviceId,
    ReadOnlyMemory<byte> FrameBytes,
    DateTimeOffset ReceivedAtUtc,
    string SourceEndpoint);

public sealed record ExtractedIdentifierCandidate(
    IdentifierType IdentifierType,
    string RawValue,
    DateTimeOffset? InstrumentTimestampUtc,
    string FieldPathDescription);

public sealed record ProtocolParseOutcome(
    ParseStatus Status,
    IReadOnlyList<ExtractedIdentifierCandidate> Candidates,
    string DiagnosticReason);

public interface IFrameExtractor
{
    FramingMode Mode { get; }
    IReadOnlyList<RawFrame> PushBytes(RawDataChunk chunk);
    void Reset();
}

public interface IFrameExtractorFactory
{
    IFrameExtractor Create(Guid deviceId, FramingMode mode, string frameConfigJson);
}

public interface IProtocolParser
{
    string ParserKey { get; }
    ProtocolParseOutcome Parse(
        RawFrame frame,
        ParserProfile profile,
        IdentifierType targetIdentifierType);
}

public interface IProtocolRegistry
{
    IProtocolParser Resolve(string parserKey);
    IReadOnlyCollection<string> RegisteredParserKeys { get; }
}
