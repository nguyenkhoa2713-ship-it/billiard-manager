using BilliardManager.Data;
using BilliardManager.Security;
using BilliardManager.Shop;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace BilliardManager.Pages;

public class AuditModel(IStore store, AuditLog audit) : PageModel
{
    public List<AuditEntry> Entries { get; private set; } = [];
    public int Count { get; private set; }
    public int? Tampered { get; private set; }

    public async Task OnGetAsync()
    {
        var all = await store.ListAuditAsync();
        Count = all.Count;
        Entries = all.Reverse().Take(200).ToList();
        Tampered = await audit.FindTamperedAsync();
    }
}
