using BilliardManager.Security;
using BilliardManager.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace BilliardManager.Pages;

[AllowAnonymous]
public class LoginModel(AccountService accounts) : PageModel
{
    public string? Error { get; private set; }

    public async Task<IActionResult> OnPostAsync(string? username, string? password, string? code)
    {
        var account = await accounts.SignInAsync(username?.Trim() ?? "", Limit(password), Limit(code));
        if (account is null)
        {
            // Một thông báo chung, không tiết lộ tài khoản có tồn tại hay đang bị khóa.
            Error = "Không đăng nhập được. Kiểm tra lại thông tin hoặc thử lại sau 15 phút.";
            return Page();
        }
        await AppBuilder.SignInAsync(HttpContext, account);
        return Redirect("/");
    }

    private static string Limit(string? s) => s is { Length: <= PasswordPolicy.MaxLength } ? s : "";
}
