# HƯỚNG DẪN XỬ LÝ LỖI CỔNG COM & CHIA TÍN HIỆU AN TOÀN

## Khi ORIO báo trạng thái đỏ `Port Conflict`
Windows không cho phép 2 phần mềm mở trực tiếp cùng 1 cổng COM vật lý. Tuyệt đối **không tắt phần mềm trung gian / LIS đang chạy**. Áp dụng 1 trong 3 phương án sau:

1. **Phương án A – Hardware RS232 Passive Tap (Khuyến nghị cao nhất cho phòng xét nghiệm):**
   - Dùng bộ chia chữ Y thụ động chuyên dụng chỉ trích chân **RX (chân 2)** và **GND (chân 5)** đưa sang cổng USB-to-Serial của máy chạy ORIO; **để hở hoàn toàn chân TX (chân 3)** để cách ly điện 1 chiều.
   - Chọn chế độ `HardwareTap` trong ORIO.
2. **Phương án B – Bộ chuyển đổi Serial-to-TCP (Moxa / USR-TCP232):**
   - Cấu hình thiết bị chuyển đổi phát luồng TCP qua mạng LAN nội bộ.
   - Chọn chế độ `SerialToTcpClient` hoặc `SerialToTcpServer` trong ORIO.
3. **Phương án C – Serial Bridge / Mirroring:**
   - Sử dụng phần mềm chia cổng thương mại đã được kiểm chứng trên Windows để tạo cặp cổng COM ảo bản sao, cấp cổng bản sao cho ORIO ở chế độ `SerialMirror`.

## Khi Windows đổi số COM sau khi rút cắm cáp USB
- Vào **Cấu hình thiết bị** -> bấm **Quét cổng COM trên Windows** để xem cổng mới được gán -> cập nhật lại trường `Cổng COM` và bấm **Lưu cấu hình**, sau đó bấm **Kết nối lại** ở màn hình Giám sát.
