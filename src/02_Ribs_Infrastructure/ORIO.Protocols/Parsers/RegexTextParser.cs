using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;

namespace ORIO.Protocols.Parsers;

/// <summary>
/// Parser văn bản tùy biến theo biểu thức Regex có nhóm định danh rõ ràng (ví dụ: SID=(?<id>[0-9A-Za-z-]+)).
/// </summary>
public sealed class RegexTextParser : IProtocolParser
{
    public const string Key = "REGEX_TEXT";
    public string ParserKey => Key;

    public ProtocolParseOutcome Parse(
        RawFrame frame,
        ParserProfile profile,
        IdentifierType targetIdentifierType)
    {
        RegexRules rules = ParseRules(profile.ExtractionRulesJson);
        if (string.IsNullOrWhiteSpace(rules.Pattern))
        {
            return new ProtocolParseOutcome(
                ParseStatus.NeedsConfiguration,
                Array.Empty<ExtractedIdentifierCandidate>(),
                "Profile REGEX_TEXT chưa cấu hình trường Pattern trong ExtractionRulesJson.");
        }

        string text = Encoding.UTF8.GetString(frame.FrameBytes.Span);
        try
        {
            Match match = Regex.Match(text, rules.Pattern, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(150));
            if (!match.Success)
            {
                return new ProtocolParseOutcome(
                    ParseStatus.Unparsed,
                    Array.Empty<ExtractedIdentifierCandidate>(),
                    "Bản tin không khớp mẫu Regex đã cấu hình.");
            }

            Group group = !string.IsNullOrWhiteSpace(rules.GroupName)
                ? match.Groups[rules.GroupName]
                : (match.Groups.Count > 1 ? match.Groups[1] : match.Groups[0]);

            if (!group.Success || string.IsNullOrWhiteSpace(group.Value))
            {
                return new ProtocolParseOutcome(
                    ParseStatus.Unparsed,
                    Array.Empty<ExtractedIdentifierCandidate>(),
                    "Khớp mẫu nhưng nhóm trích xuất ID rỗng.");
            }

            var candidate = new ExtractedIdentifierCandidate(
                targetIdentifierType,
                group.Value,
                null,
                $"Regex({rules.GroupName ?? "Group1"})");

            return new ProtocolParseOutcome(
                ParseStatus.Success,
                [candidate],
                $"Trích xuất thành công {targetIdentifierType} bằng Regex.");
        }
        catch (ArgumentException ex)
        {
            return new ProtocolParseOutcome(
                ParseStatus.ParseError,
                Array.Empty<ExtractedIdentifierCandidate>(),
                $"Biểu thức Regex không hợp lệ: {ex.Message}");
        }
    }

    private static RegexRules ParseRules(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new RegexRules();
        }

        try
        {
            return JsonSerializer.Deserialize<RegexRules>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? new RegexRules();
        }
        catch (JsonException)
        {
            return new RegexRules();
        }
    }

    private sealed class RegexRules
    {
        public string? Pattern { get; set; }
        public string? GroupName { get; set; } = "id";
    }
}
