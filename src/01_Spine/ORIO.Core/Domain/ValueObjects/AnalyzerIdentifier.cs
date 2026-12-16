namespace ORIO.Core.Domain.ValueObjects;

/// <summary>
/// Đại diện bất biến cho mã định danh mẫu xét nghiệm.
/// Luôn lưu dưới dạng chuỗi nguyên bản, bảo toàn tuyệt đối các số 0 ở đầu.
/// </summary>
public readonly record struct AnalyzerIdentifier
{
    public string Value { get; }

    public AnalyzerIdentifier(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Mã định danh không được rỗng hoặc chỉ chứa khoảng trắng.", nameof(value));
        }

        Value = value;
    }

    public int Length => Value.Length;

    public bool HasLeadingZero => Value.Length > 0 && Value[0] == '0';

    public static bool TryCreate(string? rawValue, out AnalyzerIdentifier identifier)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            identifier = default;
            return false;
        }

        identifier = new AnalyzerIdentifier(rawValue);
        return true;
    }

    public override string ToString() => Value;
}
