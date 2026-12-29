# Billiard Manager

Ứng dụng web quản lý quán bi da: ASP.NET Core Razor Pages (.NET 10), PostgreSQL, Docker.
Phát triển tiếp từ đồ án nhóm môn Công nghệ .NET (bản gốc là ứng dụng WPF).
Trọng tâm là **chống gian lận và bảo mật** cho quán nhỏ: phân quyền, xác thực 2 lớp, nhật ký phát hiện sửa đổi.

![Sơ đồ bàn](docs/screenshots/floor.png)
![Màn hình gọi món và thanh toán](docs/screenshots/session.png)
![Nhật ký thao tác](docs/screenshots/audit.png)

- Mô hình mối đe dọa: [docs/THREAT_MODEL.md](docs/THREAT_MODEL.md)
- Kết quả kiểm thử bảo mật: [docs/SECURITY_TESTING.md](docs/SECURITY_TESTING.md)

## Chạy trên máy

Chỉ cần Docker Desktop.

```bash
cp .env.example .env      # rồi mở .env, điền 2 mật khẩu
docker compose up --build
```

Mở http://127.0.0.1:8090, đăng nhập `admin` bằng `ADMIN_PASSWORD`. Hệ thống bắt đổi mật khẩu ngay.

- Dừng: `Ctrl+C`, hoặc `docker compose down`
- Xóa sạch dữ liệu để làm lại: `docker compose down -v`

### Chạy với HTTPS

```bash
docker compose -f compose.yaml -f compose.https.yaml up -d --build
```

Mở https://localhost:8443. Trình duyệt cảnh báo vì chứng chỉ do máy tự cấp. Quay lại HTTP: `docker compose up -d --remove-orphans`.

### Xác thực 2 lớp

Quản lý và admin vào **Bảo mật 2 lớp**, thêm khóa vào ứng dụng xác thực (Google hoặc Microsoft Authenticator), rồi nhập mã để bật.

## Chạy kiểm thử

```bash
docker compose run --rm test
```

Kiểm thử gồm nghiệp vụ (chạy cả trên kho dữ liệu giả và trên PostgreSQL, trong database riêng `bida_test`) và ứng dụng web qua HTTP. GitHub Actions (CI) chạy khi đẩy mã.

## Chức năng
- Sơ đồ bàn, mở bàn, gọi món (tự trừ kho), thanh toán tiền mặt hoặc chuyển khoản
- Mở ca, chốt ca, đối soát tiền mặt
- Hóa đơn, đề nghị và duyệt hủy
- Quản lý món, bàn, tài khoản; báo cáo doanh thu; nhật ký thao tác

## Chống gian lận

| Rủi ro | Biện pháp |
|---|---|
| Xóa hóa đơn để lấy tiền | Không có xóa; hủy phải có lý do và người khác duyệt |
| Giảm giá tùy tiện | Nhân viên tối đa 10%, quản lý 30%, bắt buộc lý do |
| Bỏ món khỏi hóa đơn | Chỉ quản lý hủy món, có lý do |
| Sửa số tiền từ trình duyệt | Máy chủ tự tính lại toàn bộ |
| Thiếu tiền két | Chốt ca đếm mù: nhập số đếm được trước khi thấy số hệ thống |
| Sửa nhật ký trong database | Chuỗi HMAC, khóa lưu ngoài database |

## Bảo mật

| Rủi ro | Biện pháp |
|---|---|
| Lộ mật khẩu | Chỉ lưu hash có salt (PBKDF2, `PasswordHasher` của ASP.NET Core) |
| Đoán mật khẩu | Khóa 15 phút sau 5 lần sai, giới hạn 10 lần thử/phút theo IP, thông báo lỗi chung |
| Lộ mật khẩu rồi bị đăng nhập | Xác thực 2 lớp TOTP (tùy chọn): khóa được mã hóa, mỗi mã chỉ dùng một lần |
| Mật khẩu mặc định | Không có; mật khẩu tạm phải đổi ở lần đăng nhập đầu |
| Vượt quyền | Kiểm tra quyền phía máy chủ, mặc định từ chối |
| Phiên bị đánh cắp | Cookie HttpOnly, SameSite=Strict; đăng xuất, khóa hay đổi quyền làm mất phiên |
| SQL injection | Truy vấn tham số |
| CSRF, XSS, clickjacking | Antiforgery token, Razor tự mã hóa đầu ra, CSP, X-Frame-Options, Permissions-Policy, các header Cross-Origin |
| Lộ bí mật trên Git | Mật khẩu nằm trong `.env`, không commit |

### Giới hạn hiện tại
- Mặc định chạy HTTP trên localhost; HTTPS dùng chứng chỉ tự cấp. Đưa lên mạng cần tên miền và chứng chỉ thật.
- Xác thực 2 lớp chưa bắt buộc và chưa có mã khôi phục.
- Khóa chống đăng nhập song song chỉ đúng khi chạy một máy chủ.
- Ai biết tên tài khoản có thể cố tình nhập sai để khóa tạm tài khoản đó.
- Khóa mã hóa cookie và khóa ký nhật ký lưu trong volume Docker, chưa được mã hóa.
- Nhật ký phát hiện được việc sửa hoặc xóa ở giữa, nhưng không phát hiện được việc cắt bỏ các dòng cuối.
- Hủy hóa đơn cần hai người; quán chỉ có một quản lý thì hóa đơn do chính người đó lập không hủy được.
- Đọc dữ liệu bằng cách tải cả bảng rồi lọc, đủ cho quán nhỏ; dữ liệu lớn cần lọc ở database.

## Lộ trình
- [x] Đợt 1: khung web, đăng nhập, phân quyền, quản lý tài khoản
- [x] Đợt 2: bàn, gọi món, thanh toán, hủy hóa đơn có duyệt, giới hạn giảm giá, nhật ký thao tác, chốt ca
- [x] Đợt 3: CI, kiểm thử database, mô hình mối đe dọa
- [x] Đợt 4: giao diện mới, xác thực 2 lớp, HTTPS cục bộ, quét OWASP ZAP cơ bản
- [ ] Bắt buộc 2FA cho quản lý và admin, quét các trang sau đăng nhập, triển khai bản demo
