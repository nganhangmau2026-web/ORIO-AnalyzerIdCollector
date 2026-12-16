using System.IO;
using System.Text;
using ORIO.Core.Domain.Entities;

namespace ORIO.Desktop.Services;

public static class CsvExportService
{
    /// <summary>
    /// Xuất CSV định dạng UTF-8 BOM, bọc chuỗi ID theo dạng Excel-safe (="00012345")
    /// để khi mở bằng Microsoft Excel không bị tự cắt mất số 0 ở đầu.
    /// </summary>
    public static async Task ExportIdEventsAsync(
        string filePath,
        IEnumerable<CapturedIdEvent> events,
        CancellationToken cancellationToken)
    {
        var sb = new StringBuilder();
        sb.AppendLine("EventId,ThoiGian_Local,MaThietBi,TenThietBi,LoaiID,GiaTriID,TrangThaiPhanTich,TrangThaiTrung,NguonKetNoi,MessageHash");

        foreach (CapturedIdEvent e in events)
        {
            string localTime = e.ReceivedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
            string safeId = string.IsNullOrEmpty(e.IdentifierValue)
                ? string.Empty
                : $"=\"\"{Escape(e.IdentifierValue)}\"\"";

            sb.Append(e.EventId).Append(',')
              .Append(Quote(localTime)).Append(',')
              .Append(Quote(e.DeviceCode)).Append(',')
              .Append(Quote(e.DeviceName)).Append(',')
              .Append(Quote(e.IdentifierType.ToString())).Append(',')
              .Append('"').Append(safeId).Append('"').Append(',')
              .Append(Quote(e.ParseStatus.ToString())).Append(',')
              .Append(Quote(e.DuplicateStatus.ToString())).Append(',')
              .Append(Quote(e.SourceConnection)).Append(',')
              .Append(Quote(e.MessageHash))
              .AppendLine();
        }

        await File.WriteAllTextAsync(filePath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), cancellationToken)
            .ConfigureAwait(false);
    }

    private static string Quote(string? value) => $"\"{Escape(value)}\"";

    private static string Escape(string? value) =>
        (value ?? string.Empty).Replace("\"", "\"\"", StringComparison.Ordinal);
}
