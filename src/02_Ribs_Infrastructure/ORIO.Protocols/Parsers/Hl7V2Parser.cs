using System.Text;
using System.Text.Json;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;

namespace ORIO.Protocols.Parsers;

/// <summary>
/// Parser HL7 v2.x phân biệt rõ PID (Patient ID), OBR/SAC (Sample/Specimen/Accession ID).
/// </summary>
public sealed class Hl7V2Parser : IProtocolParser
{
    public const string Key = "HL7_V2";
    public string ParserKey => Key;

    public ProtocolParseOutcome Parse(
        RawFrame frame,
        ParserProfile profile,
        IdentifierType targetIdentifierType)
    {
        string text = Encoding.UTF8.GetString(frame.FrameBytes.Span)
            .Trim('\x0B', '\x1C', '\r', '\n', ' ');

        if (string.IsNullOrWhiteSpace(text))
        {
            return new ProtocolParseOutcome(ParseStatus.Unparsed, Array.Empty<ExtractedIdentifierCandidate>(), "Bản tin HL7 rỗng.");
        }

        Hl7Rules rules = ParseRules(profile.ExtractionRulesJson);
        List<ExtractedIdentifierCandidate> candidates = [];

        string[] segments = text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        foreach (string rawSegment in segments)
        {
            string segment = rawSegment.Trim();
            string[] fields = segment.Split(rules.FieldDelimiter);
            if (fields.Length < 2)
            {
                continue;
            }

            string segName = fields[0].Trim();

            if (string.Equals(segName, "PID", StringComparison.OrdinalIgnoreCase))
            {
                string? pid = ExtractComponent(fields, rules.PidPatientFieldIndex, rules.ComponentDelimiter, 0);
                if (!string.IsNullOrWhiteSpace(pid))
                {
                    candidates.Add(new ExtractedIdentifierCandidate(
                        IdentifierType.PatientId, pid, null, $"HL7 PID-{rules.PidPatientFieldIndex}"));
                }
            }
            else if (string.Equals(segName, "OBR", StringComparison.OrdinalIgnoreCase))
            {
                string? obrSample = ExtractComponent(fields, rules.ObrSampleFieldIndex, rules.ComponentDelimiter, 0);
                if (!string.IsNullOrWhiteSpace(obrSample))
                {
                    candidates.Add(new ExtractedIdentifierCandidate(
                        IdentifierType.SampleId, obrSample, null, $"HL7 OBR-{rules.ObrSampleFieldIndex}"));
                    candidates.Add(new ExtractedIdentifierCandidate(
                        IdentifierType.AccessionNumber, obrSample, null, $"HL7 OBR-{rules.ObrSampleFieldIndex}"));
                }
            }
            else if (string.Equals(segName, "SAC", StringComparison.OrdinalIgnoreCase))
            {
                string? sacBarcode = ExtractComponent(fields, rules.SacBarcodeFieldIndex, rules.ComponentDelimiter, 0);
                if (!string.IsNullOrWhiteSpace(sacBarcode))
                {
                    candidates.Add(new ExtractedIdentifierCandidate(
                        IdentifierType.Barcode, sacBarcode, null, $"HL7 SAC-{rules.SacBarcodeFieldIndex}"));
                    candidates.Add(new ExtractedIdentifierCandidate(
                        IdentifierType.SpecimenId, sacBarcode, null, $"HL7 SAC-{rules.SacBarcodeFieldIndex}"));
                }
            }
        }

        ExtractedIdentifierCandidate? matched = candidates.FirstOrDefault(c => c.IdentifierType == targetIdentifierType);
        if (matched is null)
        {
            return new ProtocolParseOutcome(
                ParseStatus.Unparsed,
                candidates,
                $"Không tìm thấy trường {targetIdentifierType} trong bản tin HL7.");
        }

        return new ProtocolParseOutcome(
            ParseStatus.Success,
            candidates,
            $"Trích xuất thành công {targetIdentifierType} tại {matched.FieldPathDescription}.");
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

        string[] comps = fieldValue.Split(componentDelimiter);
        if (componentIndex < 0 || componentIndex >= comps.Length)
        {
            return null;
        }

        string val = comps[componentIndex].Trim();
        return string.IsNullOrEmpty(val) ? null : val;
    }

    private static Hl7Rules ParseRules(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new Hl7Rules();
        }

        try
        {
            return JsonSerializer.Deserialize<Hl7Rules>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? new Hl7Rules();
        }
        catch (JsonException)
        {
            return new Hl7Rules();
        }
    }

    private sealed class Hl7Rules
    {
        public char FieldDelimiter { get; set; } = '|';
        public char ComponentDelimiter { get; set; } = '^';
        public int PidPatientFieldIndex { get; set; } = 3;
        public int ObrSampleFieldIndex { get; set; } = 3;
        public int SacBarcodeFieldIndex { get; set; } = 3;
    }
}
