using System.Text;

namespace ORIO.Protocols.Diagnostics;

public sealed record FormattedDiagnosticPacket(
    string HexDump,
    string AnnotatedAscii,
    int ByteCount);

public static class HexAsciiFormatter
{
    public static FormattedDiagnosticPacket Format(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty)
        {
            return new FormattedDiagnosticPacket(string.Empty, string.Empty, 0);
        }

        var hex = new StringBuilder(bytes.Length * 3);
        var ascii = new StringBuilder(bytes.Length * 2);

        for (int i = 0; i < bytes.Length; i++)
        {
            byte b = bytes[i];
            if (i > 0)
            {
                hex.Append(' ');
            }

            hex.Append(b.ToString("X2"));

            ascii.Append(b switch
            {
                0x02 => "<STX>",
                0x03 => "<ETX>",
                0x04 => "<EOT>",
                0x05 => "<ENQ>",
                0x06 => "<ACK>",
                0x0A => "<LF>",
                0x0B => "<VT>",
                0x0D => "<CR>",
                0x15 => "<NAK>",
                0x17 => "<ETB>",
                0x1C => "<FS>",
                >= 0x20 and <= 0x7E => ((char)b).ToString(),
                _ => $"<0x{b:X2}>"
            });
        }

        return new FormattedDiagnosticPacket(hex.ToString(), ascii.ToString(), bytes.Length);
    }
}
