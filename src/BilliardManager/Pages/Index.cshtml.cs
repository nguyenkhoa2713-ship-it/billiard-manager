using BilliardManager.Data;
using BilliardManager.Shop;
using BilliardManager.Web;
using Microsoft.AspNetCore.Mvc;

namespace BilliardManager.Pages;

public class IndexModel(IStore store, ShopService shop) : ShopPage
{
    public IReadOnlyList<BilliardTable> Tables { get; private set; } = [];
    public List<PlaySession> Open { get; private set; } = [];

    public async Task OnGetAsync()
    {
        Tables = await store.ListTablesAsync();
        Open = (await store.ListSessionsAsync()).Where(s => s.EndedAt is null).ToList();
    }

    public async Task<IActionResult> OnPostAsync(int tableId) =>
        Done(await shop.OpenTableAsync(ActorId, tableId), "/Index");
}
