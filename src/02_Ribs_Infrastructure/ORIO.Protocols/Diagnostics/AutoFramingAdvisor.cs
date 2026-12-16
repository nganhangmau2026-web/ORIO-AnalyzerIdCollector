using ORIO.Core.Domain.Enums;

namespace ORIO.Protocols.Diagnostics;

public sealed record FramingRecommendation(
    FramingMode SuggestedMode,
    string SuggestedParserKey,
    string Explanation);

public static class AutoFramingAdvisor
{
    public static FramingRecommendation Analyze(ReadOnlySpan<byte> sampleBytes)
    {
        if (sampleBytes.IsEmpty)
        {
            return new FramingRecommendation(
                FramingMode.CrLf,
                "UNCONFIGURED",
                "Chưa có dữ liệu mẫu để phân tích.");
        }

        bool hasStx = sampleBytes.IndexOf((byte)0x02) >= 0;
        bool hasEtx = sampleBytes.IndexOf((byte)0x03) >= 0 || sampleBytes.IndexOf((byte)0x17) >= 0;
        if (hasStx && hasEtx)
        {
            return new FramingRecommendation(
                FramingMode.StxEtx,
                "ASTM_E1394",
                "Phát hiện cặp ký tự điều khiển <STX>/<ETX> đặc trưng chuẩn ASTM.");
        }

        bool hasVt = sampleBytes.IndexOf((byte)0x0B) >= 0;
        bool hasFs = sampleBytes.IndexOf((byte)0x1C) >= 0;
        if (hasVt || hasFs)
        {
            return new FramingRecommendation(
                FramingMode.CrLf,
                "HL7_V2",
                "Phát hiện khung MLLP (<VT>/<FS>) đặc trưng chuẩn HL7 v2.x.");
        }

        bool hasCrLf = false;
        for (int i = 0; i < sampleBytes.Length - 1; i++)
        {
            if (sampleBytes[i] == 0x0D && sampleBytes[i + 1] == 0x0A)
            {
                hasCrLf = true;
                break;
            }
        }

        if (hasCrLf)
        {
            return new FramingRecommendation(
                FramingMode.CrLf,
                "REGEX_TEXT",
                "Phát hiện ngắt dòng chuẩn <CR><LF>; phù hợp cắt khung CrLf.");
        }

        if (sampleBytes.IndexOf((byte)0x0D) >= 0)
        {
            return new FramingRecommendation(
                FramingMode.Cr,
                "ASTM_E1394",
                "Phát hiện ký tự kết thúc dòng <CR> (0x0D).");
        }

        if (sampleBytes.IndexOf((byte)0x0A) >= 0)
        {
            return new FramingRecommendation(
                FramingMode.Lf,
                "REGEX_TEXT",
                "Phát hiện ký tự kết thúc dòng <LF> (0x0A).");
        }

        return new FramingRecommendation(
            FramingMode.IdleTimeout,
            "REGEX_TEXT",
            "Không phát hiện ký tự ngắt dòng rõ ràng; khuyến nghị dùng IdleTimeout hoặc FixedLength.");
    }
}
