using System.Text;
using System.Text.Json;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;

namespace ORIO.Protocols.Parsers;

/// <summary>
/// Parser ASTM E1394 phân biệt rõ trường Patient ID (bản ghi P) và Sample/Specimen ID (bản ghi O).
/// Không bao giờ lấy ngẫu nhiên một dãy số bất kỳ trong bản tin.
/// </summary>
public sealed class AstmE1394Parser : IProtocolParser
{
    public const string Key = "ASTM_E1394";
    public string ParserKey => Key;

    public ProtocolParseOutcome Parse(
        RawFrame frame,
        ParserProfile profile,
        IdentifierType targetIdentifierType)
    {
        string text = Encoding.ASCII.GetString(frame.FrameBytes.Span);
        if (string.IsNullOrWhiteSpace(text))
        {
            return new ProtocolParseOutcome(ParseStatus.Unparsed, Array.Empty<ExtractedIdentifierCandidate>(), "Khung dữ liệu rỗng.");
        }

        AstmRules rules = ParseRules(profile.ExtractionRulesJson);
        List<ExtractedIdentifierCandidate> candidates = [];

        string[] lines = text.Split(['', '
'], StringSplitOptions.RemoveEmptyEntries);
        foreach (string rawLine in lines)
        {
            string line = StripFrameNumberPrefix(rawLine.Trim());
            if (line.Length < 2)
            {
                continue;
            }

            string[] fields = line.Split(rules.FieldDelimiter);
            string recordType = fields[0].Trim();

            if (string.Equals(recordType, "P", StringComparison.OrdinalIgnoreCase))
            {
                string? patientId = ExtractComponent(fields, rules.PatientIdFieldIndex, rules.ComponentDelimiter, rules.PatientIdComponentIndex);
                if (!string.IsNullOrWhiteSpace(patientId))
                {
                    candidates.Add(new ExtractedIdentifierCandidate(
                        IdentifierType.PatientId,
                        patientId,
                        null,
                        $"ASTM P.{rules.PatientIdFieldIndex}.{rules.PatientIdComponentIndex}"));
                }
            }
            else if (string.Equals(recordType, "O", StringComparison.OrdinalIgnoreCase))
            {
                string? specimenId = ExtractComponent(fields, rules.OrderSampleIdFieldIndex, rules.ComponentDelimiter, rules.OrderSampleIdComponentIndex);
                if (!string.IsNullOrWhiteSpace(specimenId))
                {
                    candidates.Add(new ExtractedIdentifierCandidate(
                        IdentifierType.SampleId,
                        specimenId,
                        null,
                        $"ASTM O.{rules.OrderSampleIdFieldIndex}.{rules.OrderSampleIdComponentIndex}"));

                    candidates.Add(new ExtractedIdentifierCandidate(
                        IdentifierType.SpecimenId,
                        specimenId,
                        null,
                        $"ASTM O.{rules.OrderSampleIdFieldIndex}.{rules.OrderSampleIdComponentIndex}"));

                    candidates.Add(new ExtractedIdentifierCandidate(
                        IdentifierType.Barcode,
                        specimenId,
                        null,
                        $"ASTM O.{rules.OrderSampleIdFieldIndex}.{rules.OrderSampleIdComponentIndex}"));
                }
            }
        }

        ExtractedIdentifierCandidate? matched = candidates.FirstOrDefault(c => c.IdentifierType == targetIdentifierType);
        if (matched is null)
        {
            return new ProtocolParseOutcome(
                ParseStatus.Unparsed,
                candidates,
                $"Không tìm thấy trường {targetIdentifierType} theo cấu trúc ASTM E1394.");
        }

        return new ProtocolParseOutcome(
            ParseStatus.Success,
            candidates,
            $"Trích xuất thành công {targetIdentifierType} tại {matched.FieldPathDescription}.");
    }

    private static string StripFrameNumberPrefix(string line)
    {
        // ASTM khung thường bắt đầu bằng 1 chữ số thứ tự frame (0..7) trước ký tự loại bản ghi (H, P, O, R, L)
        if (line.Length >= 3 && char.IsDigit(line[0]) && char.IsLetter(line[1]) && line[2] == '|')
        {
            return line[1..];
        }

        return line;
    }

    private static string? ExtractComponent(string[] fields, int fieldIndex, char componentDelimiter, int componentIndex)
    {
        if (fieldIndex < 0 || fieldIndex >= fields.Length)
        {
            return null;
        }

        string fieldValue = fields[fieldIndex];
        if (string.IsNullOrWhiteSpace(fieldValue))
        {
            return null;
        }

        string[] components = fieldValue.Split(componentDelimiter);
        if (componentIndex < 0 || componentIndex >= components.Length)
        {
            return null;
        }

        string value = components[componentIndex].Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }

    private static AstmRules ParseRules(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new AstmRules();
        }

        try
        {
            return JsonSerializer.Deserialize<AstmRules>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? new AstmRules();
        }
        catch (JsonException)
        {
            return new AstmRules();
        }
    }

    private sealed class AstmRules
    {
        public char FieldDelimiter { get; set; } = '|';
        public char ComponentDelimiter { get; set; } = '^';
        public int PatientIdFieldIndex { get; set; } = 3;
        public int PatientIdComponentIndex { get; set; } = 0;
        public int OrderSampleIdFieldIndex { get; set; } = 2;
        public int OrderSampleIdComponentIndex { get; set; } = 0;
    }
}
