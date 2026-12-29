using BilliardManager.Data;
using BilliardManager.Security;
using BilliardManager.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace BilliardManager.Pages;

public class TwoFactorModel(AccountService accounts, IStore store) : PageModel
{
    public string? Error { get; private set; }
    /// <summary>Khóa đang chờ xác nhận; null nghĩa là tài khoản đã bật.</summary>
    public string? Secret { get; private set; }

    public async Task OnGetAsync() =>
        Secret = (await store.FindByIdAsync(User.UserId()))!.TotpSecret is null ? Totp.NewSecret() : null;

    public async Task<IActionResult> OnPostAsync(string? secret, string? password, string? code)
    {
        if (secret is not null && (secret.Length != 32 || !secret.All(c => char.IsAsciiLetterUpper(c) || c is >= '2' and <= '7')))
            return BadRequest();
        Error = await accounts.SetTwoFactorAsync(User.UserId(), password ?? "", secret, code ?? "");
        if (Error is not null) { Secret = secret; return Page(); }
        await AppBuilder.SignInAsync(HttpContext, (await store.FindByIdAsync(User.UserId()))!);
        TempData["Message"] = secret is null ? "Đã tắt xác thực 2 lớp." : "Đã bật xác thực 2 lớp.";
        return Redirect("/");
    }
}
