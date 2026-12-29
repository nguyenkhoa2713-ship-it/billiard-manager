using Microsoft.AspNetCore.Identity;

namespace BilliardManager.Security;

/// <summary>
/// Kiểm tra đăng nhập và khóa tạm tài khoản. Lớp này chỉ sửa đối tượng Account;
/// nơi gọi chịu trách nhiệm lưu xuống database.
/// </summary>
public class Authenticator(IPasswordHasher<Account> hasher, TimeProvider clock)
{
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(15);

    // Hash giả để thời gian xử lý khi sai tên đăng nhập gần giống khi sai mật khẩu.
    private readonly string _dummyHash =
        hasher.HashPassword(Dummy(), Guid.NewGuid().ToString());

    public bool TrySignIn(Account? account, string password)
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

        if (result == PasswordVerificationResult.Failed)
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
        if (result == PasswordVerificationResult.SuccessRehashNeeded)
            account.PasswordHash = hasher.HashPassword(account, password);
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
