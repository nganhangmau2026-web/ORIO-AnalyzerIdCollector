using System.Text.RegularExpressions;
using ORIO.Core.Domain.Entities;
using ORIO.Core.Domain.ValueObjects;
using ORIO.Core.Shared;

namespace ORIO.Core.Services;

public interface IIdValidationEngine
{
    AppResult<AnalyzerIdentifier> Validate(string? rawIdentifier, ParserProfile profile);
}

public sealed class IdValidationEngine : IIdValidationEngine
{
    public AppResult<AnalyzerIdentifier> Validate(string? rawIdentifier, ParserProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        if (!AnalyzerIdentifier.TryCreate(rawIdentifier, out AnalyzerIdentifier identifier))
        {
            return AppResult<AnalyzerIdentifier>.Failure(
                "ID_EMPTY",
                "Mã định danh rỗng hoặc không tồn tại.");
        }

        if (identifier.Length < profile.MinIdLength)
        {
            return AppResult<AnalyzerIdentifier>.Failure(
                "ID_TOO_SHORT",
                $"Độ dài ID ({identifier.Length}) nhỏ hơn mức tối thiểu cấu hình ({profile.MinIdLength}).");
        }

        if (identifier.Length > profile.MaxIdLength)
        {
            return AppResult<AnalyzerIdentifier>.Failure(
                "ID_TOO_LONG",
                $"Độ dài ID ({identifier.Length}) vượt quá giới hạn cấu hình ({profile.MaxIdLength}).");
        }

        if (!string.IsNullOrWhiteSpace(profile.AllowedCharactersPattern))
        {
            bool isFormatValid = Regex.IsMatch(
                identifier.Value,
                profile.AllowedCharactersPattern,
                RegexOptions.CultureInvariant,
                TimeSpan.FromMilliseconds(100));

            if (!isFormatValid)
            {
                return AppResult<AnalyzerIdentifier>.Failure(
                    "ID_INVALID_FORMAT",
                    "Mã định danh chứa ký tự không hợp lệ theo quy tắc thiết bị.");
            }
        }

        return AppResult<AnalyzerIdentifier>.Success(identifier);
    }
}
