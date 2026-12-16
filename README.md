# ORIO – ANALYZER ID COLLECTOR (v1.0.0)

Phần mềm Windows độc lập (C# / .NET 10 LTS, WPF, SQLite WAL, ASP.NET Core Read-Only Minimal API) thu nhận thụ động dữ liệu từ nhiều thiết bị xét nghiệm qua RS232/USB-Serial/TCP và trích xuất chính xác mã định danh mẫu xét nghiệm (ID).

## Nguyên tắc an toàn cốt lõi
- **Compile-Time Read-Only:** Tầng giao tiếp `ORIO.Communication` tuyệt đối không chứa lệnh ghi (`Write/Send`) xuống máy xét nghiệm.
- **Không chiếm quyền COM đang chạy:** Tự phát hiện xung đột cổng (`Port Conflict`) khi phần mềm trung gian đang giữ cổng và hướng dẫn chuyển sang phương án chia tín hiệu an toàn.
- **Bảo toàn số 0 đầu:** Mọi ID lưu dưới dạng chuỗi `TEXT` nguyên bản, không tự cắt/thêm ký tự, không xóa lịch sử khi trùng lặp.
- **Không lưu kết quả xét nghiệm thô:** Dữ liệu chẩn đoán Hex/ASCII chỉ tồn tại tạm trong RAM (tối đa 50 gói tin, tự hủy sau 10 phút).

## Cách chạy thử ngay với 3 thiết bị giả lập (Không cần phần cứng thật)
1. Tải gói `ORIO-AnalyzerIdCollector-win-x64` từ tab **Actions** trên GitHub sau khi build xanh.
2. Giải nén thư mục.
3. Chạy **`Simulator/ORIO.Simulator.exe`** (khởi động sẵn 3 máy xét nghiệm giả lập ở cổng `9101`, `9102`, `9103`).
4. Chạy **`Desktop/ORIO.Desktop.exe`**.
5. Vào mục **Cấu hình thiết bị** -> bấm nút **Nạp 3 máy Simulator (Test)**.
6. Chuyển sang **Giám sát thiết bị** -> bấm **Kết nối tất cả**.
7. Quay lại cửa sổ đen của `ORIO.Simulator.exe`, nhấn phím `1` hoặc `7` để phát dữ liệu và quan sát ID chạy trực tiếp trên Dashboard, ID Monitor và X-Ray Hex/ASCII.

## Tài liệu kèm theo trong thư mục `docs/`
- `docs/HUONG_DAN_CAI_DAT_VA_CHAY_THU.md`
- `docs/HUONG_DAN_XU_LY_LOI_COM_VA_DAU_DAY.md`
- `docs/HUONG_DAN_SAO_LUU_VA_KHOI_PHUC.md`
- `docs/config.sample.json`
