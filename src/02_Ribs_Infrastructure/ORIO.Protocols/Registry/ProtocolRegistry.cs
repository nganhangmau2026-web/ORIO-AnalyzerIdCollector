using ORIO.Core.Contracts;
using ORIO.Protocols.Parsers;

namespace ORIO.Protocols.Registry;

public sealed class ProtocolRegistry : IProtocolRegistry
{
    private readonly Dictionary<string, IProtocolParser> _parsers;
    private readonly IProtocolParser _fallbackParser;

    public ProtocolRegistry(IEnumerable<IProtocolParser> parsers)
    {
        ArgumentNullException.ThrowIfNull(parsers);

        _parsers = new Dictionary<string, IProtocolParser>(StringComparer.OrdinalIgnoreCase);
        foreach (IProtocolParser parser in parsers)
        {
            _parsers[parser.ParserKey] = parser;
        }

        _fallbackParser = _parsers.TryGetValue(UnconfiguredParser.Key, out IProtocolParser? fallback)
            ? fallback
            : new UnconfiguredParser();
    }

    public IReadOnlyCollection<string> RegisteredParserKeys => _parsers.Keys;

    public IProtocolParser Resolve(string parserKey)
    {
        if (string.IsNullOrWhiteSpace(parserKey))
        {
            return _fallbackParser;
        }

        return _parsers.TryGetValue(parserKey.Trim(), out IProtocolParser? parser)
            ? parser
            : _fallbackParser;
    }
}
