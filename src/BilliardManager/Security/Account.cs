namespace BilliardManager.Security;

/// <summary>Tài khoản nhân viên. Chỉ lưu hash, không bao giờ lưu mật khẩu gốc.</summary>
public class Account
{
    public int Id { get; set; }
    public required string Username { get; set; }
    public required string FullName { get; set; }
    public string PasswordHash { get; set; } = "";
    public Role Role { get; set; } = Role.Staff;
    public bool IsActive { get; set; } = true;
    public bool MustChangePassword { get; set; } = true;
    /// <summary>Khóa TOTP đã mã hóa; null là chưa bật xác thực 2 lớp.</summary>
    public string? TotpSecret { get; set; }
    public long TotpLastStep { get; set; }
    public int FailedAttempts { get; set; }
    public DateTimeOffset? LockedUntil { get; set; }
    /// <summary>Đổi giá trị này để đăng xuất mọi phiên đang mở của tài khoản.</summary>
    public string SecurityStamp { get; set; } = Guid.NewGuid().ToString("N");
}
