using System.Text;
using ORIO.Core.Contracts;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.Enums;
using ORIO.Protocols.Parsers;
using Xunit;

namespace ORIO.Tests.Protocols;

public sealed class ProtocolParserTests
{
    [Fact]
    public void AstmParser_DistinguishesSampleIdFromPatientId_AndNeverGuessesOnMissingOrder()
    {
        var parser = new AstmE1394Parser();
        var profile = new ParserProfile { ParserKey = AstmE1394Parser.Key, IsVerifiedForProduction = true };

        string validAstm = "1H|\^&|||COBAS2P|1||PAT-9988773O|1|00055443||^^^TSH4R|1|^^^TSH|12345678";
        var validFrame = new RawFrame(Guid.NewGuid(), Encoding.ASCII.GetBytes(validAstm), DateTimeOffset.UtcNow, "COM3");

        ProtocolParseOutcome sampleResult = parser.Parse(validFrame, profile, IdentifierType.SampleId);
        Assert.Equal(ParseStatus.Success, sampleResult.Status);
        Assert.Equal("00055443", sampleResult.Candidates.First(c => c.IdentifierType == IdentifierType.SampleId).RawValue);

        ProtocolParseOutcome patientResult = parser.Parse(validFrame, profile, IdentifierType.PatientId);
        Assert.Equal(ParseStatus.Success, patientResult.Status);
        Assert.Equal("PAT-998877", patientResult.Candidates.First(c => c.IdentifierType == IdentifierType.PatientId).RawValue);

        // Bản tin thiếu dòng O (chỉ có nhiều số ở kết quả R) -> PHẢI Unparsed
        string missingOrder = "1H|\^&|||COBAS2R|1|^^^GLU|88776655";
        var missingFrame = new RawFrame(Guid.NewGuid(), Encoding.ASCII.GetBytes(missingOrder), DateTimeOffset.UtcNow, "COM3");
        ProtocolParseOutcome missingOutcome = parser.Parse(missingFrame, profile, IdentifierType.SampleId);
        Assert.Equal(ParseStatus.Unparsed, missingOutcome.Status);
    }

    [Fact]
    public void Hl7Parser_ExtractsExactObrSampleIdDistinctFromPid()
    {
        var parser = new Hl7V2Parser();
        var profile = new ParserProfile { ParserKey = Hl7V2Parser.Key, IsVerifiedForProduction = true };
        string hl7 = "MSH|^~\&|SYS|LAB|ORIO|H|20261216||ORU^R01|1|P|2.5PID|1||BN-776655OBR|1||00991122|CBC";
        var frame = new RawFrame(Guid.NewGuid(), Encoding.UTF8.GetBytes(hl7), DateTimeOffset.UtcNow, "TCP");

        ProtocolParseOutcome outcome = parser.Parse(frame, profile, IdentifierType.SampleId);
        Assert.Equal(ParseStatus.Success, outcome.Status);
        Assert.Equal("00991122", outcome.Candidates.First(c => c.IdentifierType == IdentifierType.SampleId).RawValue);
    }

    [Fact]
    public void RegexTextParser_IgnoresDecoyNumbersAndExtractsNamedGroup()
    {
        var parser = new RegexTextParser();
        var profile = new ParserProfile
        {
            ParserKey = RegexTextParser.Key,
            ExtractionRulesJson = "{"Pattern":"SID=(?<id>[0-9A-Za-z\\-]+)","GroupName":"id"}",
            IsVerifiedForProduction = true
        };

        string line = "SEQ=999999;LOT=112233;SID=00445566;VAL=7.5";
        var frame = new RawFrame(Guid.NewGuid(), Encoding.ASCII.GetBytes(line), DateTimeOffset.UtcNow, "COM4");

        ProtocolParseOutcome outcome = parser.Parse(frame, profile, IdentifierType.SampleId);
        Assert.Equal(ParseStatus.Success, outcome.Status);
        Assert.Equal("00445566", Assert.Single(outcome.Candidates).RawValue);
    }
}
