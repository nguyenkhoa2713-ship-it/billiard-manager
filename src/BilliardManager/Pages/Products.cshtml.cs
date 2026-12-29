using BilliardManager.Data;
using BilliardManager.Shop;
using BilliardManager.Web;
using Microsoft.AspNetCore.Mvc;

namespace BilliardManager.Pages;

public class ProductsModel(IStore store, ShopService shop) : ShopPage
{
    public IReadOnlyList<Product> Products { get; private set; } = [];
    public async Task OnGetAsync() => Products = await store.ListProductsAsync();

    public async Task<IActionResult> OnPostAsync(int id, string? name, string? unit, long price, int stock, bool active) =>
        Done(ModelState.IsValid
            ? await shop.SaveProductAsync(ActorId, new Product(id, name ?? "", unit ?? "", price, stock, active))
            : "Dữ liệu nhập không hợp lệ.", "/Products");
}
