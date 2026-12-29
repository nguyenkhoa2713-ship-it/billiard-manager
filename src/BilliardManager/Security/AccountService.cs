using System.Text.RegularExpressions;
using BilliardManager.Data;

namespace BilliardManager.Security;

public partial class AccountService(IStore store, Authenticator auth, WriteGate gate, AuditLog audit)
{
    [GeneratedRegex("^[A-Za-z0-9._-]{3,32}$")]
    private static partial Regex UsernamePattern();

    public Task<Account?> SignInAsync(string username, string password, string? code = null) => gate.RunAsync(async () =>
    {
        var account = await store.FindByUsernameAsync(username);
        var ok = auth.TrySignIn(account, password, code);
        if (account is not null) await store.UpdateAccountAsync(account);
        // Không ghi lại chuỗi người dùng gõ khi tài khoản không tồn tại (có thể là mật khẩu gõ nhầm ô).
        await audit.AddAsync(account, ok ? "Đăng nhập" : "Đăng nhập thất bại",
            account is null ? "tài khoản không tồn tại" : "");
        return ok ? account : null;
    });

    public Task<bool> SignOutAsync(int id) => gate.RunAsync(async () =>
    {
        if (await store.FindByIdAsync(id) is not { } account) return false;
        account.SecurityStamp = Guid.NewGuid().ToString("N");
        await store.UpdateAccountAsync(account);
        await audit.AddAsync(account, "Đăng xuất", "");
        return true;
    });

    /// <returns>Thông báo lỗi, hoặc null nếu thành công.</returns>
    public Task<string?> SetTwoFactorAsync(int id, string password, string? secret, string code) =>
        gate.RunAsync<string?>(async () =>
        {
            var account = await store.FindByIdAsync(id);
            if (account is null) return "Không tìm thấy tài khoản.";
            // Đang bật thì phải đưa mã để tắt; không cho ghi đè khóa cũ.
            var enabled = account.TotpSecret is not null;
            var ok = enabled == (secret is null)
                && auth.TrySignIn(account, password, code, requireCode: enabled)
                && auth.TrySetTotp(account, secret, code);
            await store.UpdateAccountAsync(account);
            if (!ok) return "Mật khẩu hoặc mã không đúng.";
            await audit.AddAsync(account, secret is null ? "Tắt xác thực 2 lớp" : "Bật xác thực 2 lớp", "");
            return null;
        });

    public Task<string?> ChangePasswordAsync(int id, string current, string next) => gate.RunAsync<string?>(async () =>
    {
        var account = await store.FindByIdAsync(id);
        if (account is null) return "Không tìm thấy tài khoản.";
        var ok = auth.TrySignIn(account, current, requireCode: false);
        await store.UpdateAccountAsync(account);
        if (!ok) return "Mật khẩu hiện tại không đúng.";
        if (next == current) return "Mật khẩu mới phải khác mật khẩu cũ.";
        if (PasswordPolicy.Validate(next, account.Username) is { } error) return error;
        auth.SetPassword(account, next, mustChange: false);
        await store.UpdateAccountAsync(account);
        await audit.AddAsync(account, "Đổi mật khẩu", "");
        return null;
    });

    /// <param name="actorId">null khi hệ thống tự tạo admin đầu tiên.</param>
    public Task<string?> CreateAsync(int? actorId, string username, string fullName, Role role, string password) =>
        gate.RunAsync<string?>(async () =>
    {
        Account? actor = null;
        if (actorId is { } a && (actor = await ActorAsync(a)) is null) return Denied;
        if (!UsernamePattern().IsMatch(username))
            return "Tên đăng nhập dài 3–32 ký tự, chỉ gồm chữ không dấu, số, dấu . _ -";
        if (string.IsNullOrWhiteSpace(fullName) || fullName.Length > 100) return "Họ tên không hợp lệ.";
        if (!Enum.IsDefined(role)) return "Vai trò không hợp lệ.";
        if (PasswordPolicy.Validate(password, username) is { } error) return error;
        var account = new Account { Username = username, FullName = fullName.Trim(), Role = role };
        auth.SetPassword(account, password, mustChange: true);
        if (!await store.AddAccountAsync(account)) return "Tên đăng nhập đã tồn tại.";
        await audit.AddAsync(actor, "Tạo tài khoản", $"{username} ({role})");
        return null;
    });

    public Task<string?> SetActiveAsync(int actorId, int targetId, bool active) =>
        ModifyOtherAsync(actorId, targetId, active ? "Mở khóa tài khoản" : "Khóa tài khoản",
            a => { a.IsActive = active; return null; });

    public Task<string?> SetRoleAsync(int actorId, int targetId, Role role) =>
        ModifyOtherAsync(actorId, targetId, $"Đổi vai trò thành {role}", a =>
        {
            if (!Enum.IsDefined(role)) return "Vai trò không hợp lệ.";
            a.Role = role;
            return null;
        });

    public Task<string?> ResetPasswordAsync(int actorId, int targetId, string password) =>
        ModifyOtherAsync(actorId, targetId, "Đặt lại mật khẩu", a =>
        {
            if (PasswordPolicy.Validate(password, a.Username) is { } error) return error;
            auth.SetPassword(a, password, mustChange: true);
            return null;
        });

    public async Task EnsureFirstAdminAsync(string? password)
    {
        if ((await store.ListAccountsAsync()).Count > 0) return;
        var error = await CreateAsync(null, "admin", "Quản trị viên", Role.Admin, password ?? "");
        if (error is not null)
            throw new InvalidOperationException("Không tạo được tài khoản admin, kiểm tra ADMIN_PASSWORD: " + error);
    }

    private const string Denied = "Bạn không có quyền thực hiện thao tác này.";

    private async Task<Account?> ActorAsync(int id) =>
        await store.FindByIdAsync(id) is { IsActive: true } a && Permissions.Allows(a.Role, Permission.ManageUsers)
            ? a : null;

    private Task<string?> ModifyOtherAsync(int actorId, int targetId, string action, Func<Account, string?> change) =>
        gate.RunAsync<string?>(async () =>
    {
        if (await ActorAsync(actorId) is not { } actor) return Denied;
        if (actorId == targetId) return "Không thể tự thay đổi tài khoản của chính mình ở đây.";
        var target = await store.FindByIdAsync(targetId);
        if (target is null) return "Không tìm thấy tài khoản.";
        if (change(target) is { } error) return error;
        target.SecurityStamp = Guid.NewGuid().ToString("N");
        await store.UpdateAccountAsync(target);
        await audit.AddAsync(actor, action, target.Username);
        return null;
    });
}
