# Kiểm thử bảo mật

## OWASP ZAP baseline (29/12/2026)
Quét thụ động, chưa đăng nhập: 0 FAIL, 4 WARN, 64 PASS.

- Non-Storable Content: chấp nhận, cố ý không cho lưu cache.
- Authentication Request / Session Management Identified: thông tin.
- Cross-Origin-Embedder-Policy: đã thêm header sau lần quét, chưa quét lại.

Giới hạn: chưa quét các trang sau đăng nhập, chưa quét chủ động.
