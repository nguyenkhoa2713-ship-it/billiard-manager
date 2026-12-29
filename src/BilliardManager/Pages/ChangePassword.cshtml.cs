using BilliardManager.Data;
using BilliardManager.Security;
using BilliardManager.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace BilliardManager.Pages;

public class ChangePasswordModel(AccountService accounts, IStore store) : PageModel
{
    public string? Error { get; private set; }

    public async Task<IActionResult> OnPostAsync(string? current, string? next, string? confirm)
    {
        Error = next != confirm
            ? "Hai lần nhập mật khẩu mới không khớp."
            : await accounts.ChangePasswordAsync(User.UserId(), current ?? "", next ?? "");
        if (Error is not null) return Page();
        await AppBuilder.SignInAsync(HttpContext, (await store.FindByIdAsync(User.UserId()))!);
        return Redirect("/");
    }
}
