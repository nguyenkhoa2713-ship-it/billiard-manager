using System.Security.Claims;
using BilliardManager.Data;
using BilliardManager.Security;
using BilliardManager.Shop;
using BilliardManager.Web;
using Microsoft.AspNetCore.Mvc;

namespace BilliardManager.Pages;

public class SessionModel(IStore store, ShopService shop, TimeProvider clock) : ShopPage
{
    public PlaySession? Session { get; private set; }
    public Bill? Bill { get; private set; }
    public string TableName { get; private set; } = "";
    public List<Product> Products { get; private set; } = [];
    public List<OrderLine> Lines { get; private set; } = [];
    private Role Role => Enum.Parse<Role>(User.FindFirstValue(ClaimTypes.Role)!);
    public bool CanVoid => Permissions.Allows(Role, Permission.VoidInvoice);
    public int MaxDiscount => Billing.MaxDiscountPercent(Role);

    public async Task<IActionResult> OnGetAsync(int id)
    {
        Session = (await store.ListSessionsAsync()).FirstOrDefault(s => s.Id == id && s.EndedAt is null);
        if (Session is null) return RedirectToPage("/Index");
        TableName = (await store.ListTablesAsync()).First(t => t.Id == Session.TableId).Name;
        Products = (await store.ListProductsAsync()).Where(p => p.IsActive && p.Stock > 0).ToList();
        Lines = (await store.ListLinesAsync()).Where(l => l.SessionId == id && !l.Removed).ToList();
        Bill = Billing.Calculate(Session, Lines, clock.GetUtcNow(), 0);
        return Page();
    }

    public async Task<IActionResult> OnPostAddAsync(int id, int productId, int quantity) =>
        Done(await shop.AddItemAsync(ActorId, id, productId, quantity), "/Session", new { id });

    public async Task<IActionResult> OnPostRemoveAsync(int id, int lineId, string? reason) =>
        Done(await shop.RemoveItemAsync(ActorId, lineId, reason), "/Session", new { id });

    public async Task<IActionResult> OnPostCancelAsync(int id, string? reason) =>
        await shop.CancelSessionAsync(ActorId, id, reason) is { } error
            ? Done(error, "/Session", new { id })
            : Done(null, "/Index");

    public async Task<IActionResult> OnPostPayAsync(int id, PaymentMethod method, int discount, string? reason)
    {
        if (!ModelState.IsValid) return Done("Dữ liệu nhập không hợp lệ.", "/Session", new { id });
        return await shop.PayAsync(ActorId, id, method, discount, reason) is { } error
            ? Done(error, "/Session", new { id })
            : Done("Đã thu tiền. Xem hóa đơn ở mục Hóa đơn.", "/Index");
    }
}
