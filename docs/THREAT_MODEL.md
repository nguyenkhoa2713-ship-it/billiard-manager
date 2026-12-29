# Mô hình mối đe dọa

Tài liệu tự đánh giá, dùng các chương của [OWASP ASVS 5.0](https://owasp.org/asvs) làm khung tham chiếu.
Đây **không** phải chứng nhận đạt cấp độ ASVS nào.

## Tài sản cần bảo vệ
Tiền thu trong ca, hóa đơn, kho hàng, tài khoản nhân viên, nhật ký thao tác.

## Ranh giới tin cậy

```mermaid
flowchart LR
  B[Trình duyệt<br/>không tin cậy] -->|HTTP, cookie, form| W[Web ASP.NET Core<br/>kiểm tra quyền và nghiệp vụ]
  W -->|truy vấn tham số| D[(PostgreSQL)]
  W --- K[[Khóa cookie và nhật ký<br/>ngoài database]]
```

## Tác nhân
Người ngoài không có tài khoản; nhân viên muốn lấy tiền hoặc hàng; quản lý lạm quyền; người sửa thẳng được database.

## Mối đe dọa (STRIDE)

| # | Loại | Mối đe dọa | Biện pháp | ASVS | Còn lại |
|---|---|---|---|---|---|
| 1 | Giả mạo | Đoán mật khẩu | Khóa sau 5 lần, giới hạn theo IP | V6 | 2FA là tùy chọn, chưa bắt buộc; có thể cố ý làm người khác bị khóa |
| 2 | Giả mạo | Dùng cookie bị lấy | HttpOnly, SameSite=Strict, đăng xuất làm mất phiên | V7 | HTTPS và cờ Secure khi chạy với compose.https.yaml; mặc định vẫn là HTTP cục bộ |
| 3 | Sửa đổi | Sửa số tiền từ trình duyệt | Máy chủ tự tính | V2 | |
| 4 | Sửa đổi | Bấm đồng thời để mở trùng bàn, thu hai lần | Khóa ghi, giao dịch, ràng buộc duy nhất | V2 | Chỉ một máy chủ |
| 5 | Sửa đổi | SQL injection, XSS | Truy vấn tham số, Razor mã hóa đầu ra, CSP | V1, V3 | |
| 6 | Sửa đổi | CSRF | Antiforgery token | V3 | |
| 7 | Chối bỏ | Chối đã hủy món, giảm giá | Nhật ký ghi người, giờ, lý do | V16 | |
| 8 | Sửa đổi | Sửa nhật ký trong database | Chuỗi HMAC | V11, V16 | Không phát hiện việc cắt bỏ dòng cuối |
| 9 | Lộ thông tin | Lộ mật khẩu | Hash PBKDF2 có salt; bí mật trong `.env` | V11, V13 | Database và volume khóa chưa mã hóa |
| 10 | Từ chối dịch vụ | Gửi dồn dập | Giới hạn trang đăng nhập | V2 | Trang khác chưa giới hạn |
| 11 | Nâng quyền | Gõ thẳng URL, gửi form giả | Kiểm tra quyền ở cả trang và lớp nghiệp vụ | V8 | |
| 12 | Gian lận | Tự lập rồi tự hủy hóa đơn | Người lập, người đề nghị không được duyệt | V2, V8 | Hai người thông đồng |
| 13 | Gian lận | Thu tiền mặt không mở bàn | Đối soát ca, theo dõi kho | ngoài phần mềm | Cần camera hoặc kiểm kê |

## Việc nên làm tiếp
1. HTTPS với chứng chỉ thật khi đưa lên mạng.
2. Bắt buộc 2FA cho quản lý và admin.
3. Lưu mã hash mới nhất của nhật ký ra nơi khác để phát hiện cắt bớt.
