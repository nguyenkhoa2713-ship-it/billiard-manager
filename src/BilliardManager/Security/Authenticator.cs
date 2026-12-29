using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

namespace BilliardManager.Security;

/// <summary>
/// Kiểm tra đăng nhập và khóa tạm tài khoản. Lớp này chỉ sửa đối tượng Account;
/// nơi gọi chịu trách nhiệm lưu xuống database.
/// </summary>
public class Authenticator(IPasswordHasher<Account> hasher, TimeProvider clock, IDataProtectionProvider? protection = null)
{
    private readonly IDataProtector _protector =
        (protection ?? new EphemeralDataProtectionProvider()).CreateProtector("totp");

    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(15);

    // Hash giả để thời gian xử lý khi sai tên đăng nhập gần giống khi sai mật khẩu.
    private readonly string _dummyHash =
        hasher.HashPassword(Dummy(), Guid.NewGuid().ToString());

    public bool TrySignIn(Account? account, string password, string? code = null, bool requireCode = true)
    {
        if (account is null)
        {
            hasher.VerifyHashedPassword(Dummy(), _dummyHash, password);
            return false;
        }

        var now = clock.GetUtcNow();
        var result = hasher.VerifyHashedPassword(account, account.PasswordHash, password);

        if (!account.IsActive || account.LockedUntil > now)
            return false;

        long? step = null;
        if (requireCode && account.TotpSecret is not null && result != PasswordVerificationResult.Failed)
            step = Totp.Match(_protector.Unprotect(account.TotpSecret), code, now, account.TotpLastStep);

        if (result == PasswordVerificationResult.Failed || (requireCode && account.TotpSecret is not null && step is null))
        {
            if (++account.FailedAttempts >= MaxFailedAttempts)
            {
                account.LockedUntil = now + LockDuration;
                account.FailedAttempts = 0;
            }
            return false;
        }

        account.FailedAttempts = 0;
        account.LockedUntil = null;
        if (step is { } used) account.TotpLastStep = used;
        if (result == PasswordVerificationResult.SuccessRehashNeeded)
            account.PasswordHash = hasher.HashPassword(account, password);
        return true;
    }

    /// <summary>Bật (secret khác null) sau khi mã đúng, hoặc tắt (secret null).</summary>
    public bool TrySetTotp(Account account, string? secret, string code)
    {
        if (secret is not null)
        {
            if (Totp.Match(secret, code, clock.GetUtcNow(), 0) is not { } step) return false;
            account.TotpLastStep = step;
        }
        account.TotpSecret = secret is null ? null : _protector.Protect(secret);
        account.SecurityStamp = Guid.NewGuid().ToString("N");
        return true;
    }

    public void SetPassword(Account account, string newPassword, bool mustChange)
    {
        account.PasswordHash = hasher.HashPassword(account, newPassword);
        account.MustChangePassword = mustChange;
        account.FailedAttempts = 0;
        account.LockedUntil = null;
        account.SecurityStamp = Guid.NewGuid().ToString("N");
    }

    private static Account Dummy() => new() { Username = "-", FullName = "-" };
}
