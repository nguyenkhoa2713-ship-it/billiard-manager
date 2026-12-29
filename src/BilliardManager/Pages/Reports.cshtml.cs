using BilliardManager.Data;
using BilliardManager.Shop;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace BilliardManager.Pages;

public class ReportsModel(IStore store, TimeProvider clock) : PageModel
{
    public DateOnly From { get; private set; }
    public DateOnly To { get; private set; }
    public List<Invoice> Valid { get; private set; } = [];
    public int VoidedCount { get; private set; }
    public List<(string Name, int Quantity, decimal Amount)> Top { get; private set; } = [];

    public async Task OnGetAsync(DateOnly? from, DateOnly? to)
    {
        var today = LocalTime.Date(clock.GetUtcNow());
        From = from ?? today;
        To = to ?? today;
        var inRange = (await store.ListInvoicesAsync())
            .Where(i => LocalTime.Date(i.CreatedAt) >= From && LocalTime.Date(i.CreatedAt) <= To).ToList();
        Valid = inRange.Where(i => i.Status != InvoiceStatus.Voided).ToList();
        VoidedCount = inRange.Count - Valid.Count;
        var sessions = Valid.Select(i => i.SessionId).ToHashSet();
        Top = (await store.ListLinesAsync()).Where(l => !l.Removed && sessions.Contains(l.SessionId))
            .GroupBy(l => l.ProductName)
            .Select(g => (g.Key, g.Sum(l => l.Quantity), g.Sum(l => l.Quantity * l.UnitPrice)))
            .OrderByDescending(x => x.Item3).Take(10).ToList();
    }
}
