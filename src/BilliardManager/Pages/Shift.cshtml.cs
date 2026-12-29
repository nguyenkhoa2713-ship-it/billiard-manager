using System.Security.Claims;
using BilliardManager.Data;
using BilliardManager.Security;
using BilliardManager.Shop;
using BilliardManager.Web;
using Microsoft.AspNetCore.Mvc;

namespace BilliardManager.Pages;

public class ShiftModel(IStore store, ShopService shop) : ShopPage
{
    public Shift? Current { get; private set; }
    public List<Shift> History { get; private set; } = [];
    public Dictionary<int, string> Names { get; private set; } = [];

    public async Task OnGetAsync()
    {
        var all = await store.ListShiftsAsync();
        var seeAll = Permissions.Allows(Enum.Parse<Role>(User.FindFirstValue(ClaimTypes.Role)!), Permission.ViewReports);
        Current = all.FirstOrDefault(s => s.UserId == User.UserId() && s.ClosedAt is null);
        History = all.Where(s => s.ClosedAt is not null && (seeAll || s.UserId == User.UserId()))
            .OrderByDescending(s => s.Id).Take(50).ToList();
        Names = (await store.ListAccountsAsync()).ToDictionary(a => a.Id, a => a.Username);
    }

    public async Task<IActionResult> OnPostOpenAsync(long? cash) =>
        Done(cash is { } c ? await shop.OpenShiftAsync(ActorId, c) : "Số tiền không hợp lệ.", "/Shift");

    public async Task<IActionResult> OnPostCloseAsync(long? cash) =>
        Done(cash is { } c ? await shop.CloseShiftAsync(ActorId, c) : "Số tiền không hợp lệ.", "/Shift");
}
