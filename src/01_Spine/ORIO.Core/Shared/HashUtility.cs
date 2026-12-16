using System.Security.Cryptography;
using System.Text;

namespace ORIO.Core.Shared;

public static class HashUtility
{
    public static string ComputeSha256Hex(ReadOnlySpan<byte> data)
    {
        Span<byte> hashBytes = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(data, hashBytes);
        return Convert.ToHexString(hashBytes);
    }

    public static string ComputeSha256Hex(string text, Encoding? encoding = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        Encoding effectiveEncoding = encoding ?? Encoding.UTF8;
        byte[] bytes = effectiveEncoding.GetBytes(text);
        return ComputeSha256Hex(bytes);
    }
}
