using BilliardManager.Data;
using BilliardManager.Shop;
using BilliardManager.Web;
using Microsoft.AspNetCore.Mvc;

namespace BilliardManager.Pages;

public class TablesModel(IStore store, ShopService shop) : ShopPage
{
    public IReadOnlyList<BilliardTable> Tables { get; private set; } = [];
    public async Task OnGetAsync() => Tables = await store.ListTablesAsync();

    public async Task<IActionResult> OnPostAsync(int id, string? name, string? type, long price, bool maintenance) =>
        Done(ModelState.IsValid
            ? await shop.SaveTableAsync(ActorId, new BilliardTable(id, name ?? "", type ?? "", price, maintenance))
            : "Dữ liệu nhập không hợp lệ.", "/Tables");
}
