namespace BilliardManager.Security;

/// <summary>Ưu tiên độ dài và chặn mật khẩu phổ biến, không ép ký tự đặc biệt.</summary>
public static class PasswordPolicy
{
    public const int MinLength = 10;
    public const int MaxLength = 128;

    private static readonly HashSet<string> Common = new(StringComparer.OrdinalIgnoreCase)
    {
        "1234567890", "0123456789", "password123", "admin12345", "qwertyuiop",
        "1111111111", "123456789a", "matkhau123", "billiards123"
    };

    /// <returns>Thông báo lỗi, hoặc null nếu mật khẩu hợp lệ.</returns>
    public static string? Validate(string? password, string username)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < MinLength)
            return $"Mật khẩu phải có ít nhất {MinLength} ký tự.";
        if (password.Length > MaxLength)
            return $"Mật khẩu tối đa {MaxLength} ký tự.";
        if (Common.Contains(password))
            return "Mật khẩu này quá phổ biến.";
        if (username.Length >= 3 && password.Contains(username, StringComparison.OrdinalIgnoreCase))
            return "Mật khẩu không được chứa tên đăng nhập.";
        return null;
    }
}
