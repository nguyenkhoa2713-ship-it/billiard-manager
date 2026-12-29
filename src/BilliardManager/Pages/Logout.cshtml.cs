using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using BilliardManager.Security;
using BilliardManager.Web;

namespace BilliardManager.Pages;

public class LogoutModel(AccountService accounts) : PageModel
{
    public IActionResult OnGet() => Redirect("/");

    public async Task<IActionResult> OnPostAsync()
    {
        // Đổi stamp để cookie đã bị sao chép cũng hết hiệu lực.
        await accounts.SignOutAsync(User.UserId());
        await HttpContext.SignOutAsync();
        return Redirect("/Login");
    }
}
