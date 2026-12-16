# HƯỚNG DẪN CÀI ĐẶT & VẬN HÀNH ORIO – ANALYZER ID COLLECTOR

## 1. Yêu cầu hệ thống
- Windows 10 / Windows 11 (64-bit).
- Không cần cài đặt thêm .NET Runtime (đã đóng gói Self-Contained).
- Quyền ghi vào thư mục `%LocalAppData%\ORIO\AnalyzerIdCollector` để lưu cơ sở dữ liệu SQLite (`orio_collector.db`) và bản sao lưu.

## 2. Triển khai từng bước tại phòng xét nghiệm
1. **Giai đoạn 1 (Kiểm thử giả lập):** Chạy song song `ORIO.Simulator.exe` và `ORIO.Desktop.exe`, kiểm chứng toàn bộ 6 màn hình, lọc ID, xuất CSV và đối chiếu Reconciliation Diff.
2. **Giai đoạn 2 (Soi gói tin thật - X-Ray):** Kết nối 01 thiết bị thực tế theo phương án an toàn (Hardware RS232 Passive Tap hoặc Serial-to-TCP). Mở **Cấu hình giao thức & X-Ray**, bật **Bắt gói X-Ray (10 phút)** để xem cấu trúc thực tế.
3. **Giai đoạn 3 (Kiểm định Parser):** Chụp mẫu gói tin thật đưa vào Bàn kiểm thử Sandbox, xác minh trích xuất chính xác `Sample ID` (không nhầm `Patient ID`), bảo toàn số `0` đầu rồi mới tích **Xác nhận đạt chuẩn Production**.
4. **Giai đoạn 4 (Đối chiếu thực tế):** Chạy thụ động trong 1 ca trực, dùng tab **Đối chiếu phần mềm trung gian (Reconciliation Diff)** so khớp 100% danh sách ID với phần mềm trung gian trước khi đưa vào vận hành đồng thời cả 3 máy.
