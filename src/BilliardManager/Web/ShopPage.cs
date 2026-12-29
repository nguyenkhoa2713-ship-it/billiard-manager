using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace BilliardManager.Web;

public abstract class ShopPage : PageModel
{
    protected int ActorId => User.UserId();

    /// <summary>Hiện kết quả thao tác rồi tải lại trang (tránh gửi lại form khi bấm F5).</summary>
    protected IActionResult Done(string? error, string page, object? routes = null)
    {
        TempData["Message"] = error ?? "Đã lưu.";
        return RedirectToPage(page, routes);
    }
}
