using System.Text;
using ORIO.Simulator;

Console.OutputEncoding = Encoding.UTF8;
Console.Title = "ORIO – ANALYZER SIMULATOR (3 MÁY XÉT NGHIỆM ĐỒNG THỜI)";

await using var device1 = new AnalyzerSimulatorServer("SIM-ASTM-01 (Miễn dịch ASTM)", 9101);
await using var device2 = new AnalyzerSimulatorServer("SIM-HL7-02  (Huyết học HL7)", 9102);
await using var device3 = new AnalyzerSimulatorServer("SIM-TXT-03  (Nước tiểu Text)", 9103);

device1.Start();
device2.Start();
device3.Start();

Console.WriteLine("======================================================================");
Console.WriteLine("  ORIO ANALYZER SIMULATOR - GIẢ LẬP ĐỒNG THỜI 03 THIẾT BỊ XÉT NGHIỆM");
Console.WriteLine("======================================================================");
Console.WriteLine("  [1] SIM-ASTM-01 : 127.0.0.1:9101  (ASTM E1394 | STX/ETX)");
Console.WriteLine("  [2] SIM-HL7-02  : 127.0.0.1:9102  (HL7 v2.x   | CRLF)");
Console.WriteLine("  [3] SIM-TXT-03  : 127.0.0.1:9103  (REGEX_TEXT | CRLF)");
Console.WriteLine("----------------------------------------------------------------------");
Console.WriteLine("  Mở ORIO.Desktop.exe -> Cấu hình thiết bị -> 'Nạp 3 máy Simulator'");
Console.WriteLine("  Sau đó vào 'Giám sát thiết bị' -> bấm 'Kết nối tất cả'.");
Console.WriteLine("======================================================================");

int counter = 100;
CancellationTokenSource? autoCts = null;

while (true)
{
    Console.WriteLine();
    Console.WriteLine("CHỌN KỊCH BẢN KIỂM THỬ:");
    Console.WriteLine("  [1] Gửi đồng thời 3 mẫu chuẩn (có số 0 đầu + phân biệt Patient/Sample ID)");
    Console.WriteLine("  [2] Gửi dữ liệu BỊ CHIA NHỎ từng 5 byte (Fragmented Packet)");
    Console.WriteLine("  [3] Gửi DỒN 3 gói tin liên tiếp trong 1 lần gửi (Coalesced Burst)");
    Console.WriteLine("  [4] Gửi ID TRÙNG LẶP trong cửa sổ thời gian (00099901)");
    Console.WriteLine("  [5] Gửi bản tin LỖI / THIẾU ID (kiểm tra Unparsed - không tự đoán)");
    Console.WriteLine("  [6] Ngắt kết nối đột ngột cả 3 máy (kiểm tra Auto-Reconnect)");
    Console.WriteLine("  [7] Bật / Tắt chế độ tự động phát liên tục mỗi 2 giây");
    Console.WriteLine("  [0] Thoát Simulator");
    Console.Write("Nhập số lựa chọn: ");

    string? choice = Console.ReadLine()?.Trim();
    if (choice == "0")
    {
        if (autoCts is not null) await autoCts.CancelAsync();
        break;
    }

    switch (choice)
    {
        case "1":
            counter++;
            string id1 = $"000{counter:D5}";
            string id2 = $"001{counter:D5}";
            string id3 = $"002{counter:D5}";
            await Task.WhenAll(
                device1.BroadcastAsync(SamplePayloads.BuildAstmSample(id1, $"PAT-{counter}")),
                device2.BroadcastAsync(SamplePayloads.BuildHl7Sample(id2, $"BN-{counter}")),
                device3.BroadcastAsync(SamplePayloads.BuildCustomTextSample(id3)));
            Console.WriteLine($"-> Đã phát 3 ID: {id1}, {id2}, {id3}");
            break;

        case "2":
            counter++;
            string fragId = $"000{counter:D5}";
            await device1.BroadcastAsync(SamplePayloads.BuildAstmSample(fragId, "PAT-FRAG"), fragmentBytes: true);
            Console.WriteLine($"-> Đã phát gói ASTM chia nhỏ từng 5 byte cho ID: {fragId}");
            break;

        case "3":
            counter++;
            byte[] p1 = SamplePayloads.BuildCustomTextSample($"003{counter:D5}");
            byte[] p2 = SamplePayloads.BuildCustomTextSample($"003{counter + 1:D5}");
            byte[] p3 = SamplePayloads.BuildCustomTextSample($"003{counter + 2:D5}");
            byte[] merged = [.. p1, .. p2, .. p3];
            await device3.BroadcastAsync(merged);
            Console.WriteLine($"-> Đã phát dồn 3 gói tin liền nhau: 003{counter:D5}..003{counter + 2:D5}");
            counter += 2;
            break;

        case "4":
            await device1.BroadcastAsync(SamplePayloads.BuildAstmSample("00099901", "PAT-DUP"));
            await Task.Delay(300);
            await device1.BroadcastAsync(SamplePayloads.BuildAstmSample("00099901", "PAT-DUP"));
            Console.WriteLine("-> Đã gửi lặp 2 lần cùng ID 00099901 (ORIO phải giữ đủ 2 dòng và gắn nhãn DuplicateInWindow).");
            break;

        case "5":
            await device1.BroadcastAsync(SamplePayloads.BuildMalformedAstm());
            Console.WriteLine("-> Đã gửi bản tin ASTM thiếu trường Sample ID (chỉ có số kết quả 99988877).");
            break;

        case "6":
            device1.DropAllConnections();
            device2.DropAllConnections();
            device3.DropAllConnections();
            Console.WriteLine("-> Đã ngắt kết nối cả 3 máy. Quan sát ORIO tự động kết nối lại sau vài giây!");
            break;

        case "7":
            if (autoCts is not null)
            {
                await autoCts.CancelAsync();
                autoCts.Dispose();
                autoCts = null;
                Console.WriteLine("-> Đã TẮT chế độ phát tự động.");
            }
            else
            {
                autoCts = new CancellationTokenSource();
                CancellationToken token = autoCts.Token;
                _ = Task.Run(async () =>
                {
                    while (!token.IsCancellationRequested)
                    {
                        int next = Interlocked.Increment(ref counter);
                        await Task.WhenAll(
                            device1.BroadcastAsync(SamplePayloads.BuildAstmSample($"000{next:D5}", $"PAT-{next}")),
                            device2.BroadcastAsync(SamplePayloads.BuildHl7Sample($"001{next:D5}", $"BN-{next}")),
                            device3.BroadcastAsync(SamplePayloads.BuildCustomTextSample($"002{next:D5}")));
                        try { await Task.Delay(2000, token); } catch (OperationCanceledException) { break; }
                    }
                }, token);
                Console.WriteLine("-> Đã BẬT chế độ tự động phát liên tục mỗi 2 giây cho cả 3 máy!");
            }
            break;
    }
}
