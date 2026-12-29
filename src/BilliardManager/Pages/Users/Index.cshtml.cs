using BilliardManager.Data;
using BilliardManager.Security;
using BilliardManager.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace BilliardManager.Pages.Users;

public class IndexModel(AccountService accounts, IStore store) : PageModel
{
    public IReadOnlyList<Account> Accounts { get; private set; } = [];
    [TempData] public string? Message { get; set; }

    public async Task OnGetAsync() => Accounts = await store.ListAccountsAsync();

    public async Task<IActionResult> OnPostCreateAsync(string? username, string? fullName, Role role, string? password) =>
        Done(await accounts.CreateAsync(User.UserId(), username?.Trim() ?? "", fullName ?? "", role, password ?? ""));

    public async Task<IActionResult> OnPostRoleAsync(int id, Role role) =>
        Done(await accounts.SetRoleAsync(User.UserId(), id, role));

    public async Task<IActionResult> OnPostActiveAsync(int id, bool active) =>
        Done(await accounts.SetActiveAsync(User.UserId(), id, active));

    public async Task<IActionResult> OnPostResetAsync(int id, string? password) =>
        Done(await accounts.ResetPasswordAsync(User.UserId(), id, password ?? ""));

    private IActionResult Done(string? error)
    {
        Message = error ?? "Đã lưu.";
        return RedirectToPage();
    }
}
