using System.Security.Claims;
using BilliardManager.Data;
using BilliardManager.Security;
using BilliardManager.Shop;
using BilliardManager.Web;
using Microsoft.AspNetCore.Mvc;

namespace BilliardManager.Pages;

public class InvoicesModel(IStore store, ShopService shop) : ShopPage
{
    private Dictionary<int, string> _names = [];
    public List<Invoice> Invoices { get; private set; } = [];
    public bool CanVoid => Permissions.Allows(Enum.Parse<Role>(User.FindFirstValue(ClaimTypes.Role)!), Permission.VoidInvoice);
    public string Name(int? id) => id is { } i && _names.TryGetValue(i, out var n) ? n : "";

    public async Task OnGetAsync()
    {
        _names = (await store.ListAccountsAsync()).ToDictionary(a => a.Id, a => a.Username);
        // Nhân viên chỉ thấy hóa đơn của mình.
        Invoices = (await store.ListInvoicesAsync())
            .Where(i => CanVoid || i.CreatedBy == User.UserId())
            .OrderByDescending(i => i.Status == InvoiceStatus.VoidRequested).ThenByDescending(i => i.Id)
            .Take(200).ToList();
    }

    public async Task<IActionResult> OnPostRequestAsync(int invoiceId, string? reason) =>
        Done(await shop.RequestVoidAsync(ActorId, invoiceId, reason), "/Invoices");

    public async Task<IActionResult> OnPostDecideAsync(int invoiceId, bool approve) =>
        Done(await shop.DecideVoidAsync(ActorId, invoiceId, approve), "/Invoices");
}
