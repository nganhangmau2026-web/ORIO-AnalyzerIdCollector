# HƯỚNG DẪN SAO LƯU & KHÔI PHỤC DỮ LIỆU SQLITE

## 1. Vị trí lưu trữ mặc định
- Cơ sở dữ liệu chính: `%LocalAppData%\ORIO\AnalyzerIdCollector\orio_collector.db`
- Thư mục sao lưu nóng: `%LocalAppData%\ORIO\AnalyzerIdCollector\Backups\`

## 2. Sao lưu nóng (Không cần dừng các máy xét nghiệm)
- Mở **Cấu hình thiết bị** hoặc **Nhật ký hệ thống & Bác sĩ Dữ liệu** -> bấm **Sao lưu nóng CSDL**.
- ORIO sử dụng SQLite Online Backup API để tạo bản sao nguyên vẹn `orio_backup_YYYYMMDD_HHmmss.db` ngay khi các thiết bị đang nhận ID liên tục.
- Nên copy định kỳ file `.db` sao lưu sang ổ đĩa dự phòng nội bộ của khoa.

## 3. Khôi phục dữ liệu
1. Thoát hoàn toàn `ORIO.Desktop.exe`.
2. Đổi tên tệp hiện tại `orio_collector.db` thành `orio_collector.db.old` (và xóa 2 tệp tạm `.db-wal`, `.db-shm` nếu có).
3. Copy tệp `orio_backup_...db` cần khôi phục vào thư mục gốc và đổi tên thành `orio_collector.db`.
4. Mở lại `ORIO.Desktop.exe` và bấm **Kiểm tra sức khỏe SQLite** để xác nhận `PRAGMA quick_check = ok`.
