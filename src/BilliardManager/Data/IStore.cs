using BilliardManager.Security;
using BilliardManager.Shop;

namespace BilliardManager.Data;

/// <summary>Chỉ lưu và đọc dữ liệu; mọi quy tắc nghiệp vụ nằm ở lớp service.</summary>
public interface IStore
{
    /// <summary>Chạy trong một giao dịch: hoặc ghi hết, hoặc không ghi gì.</summary>
    Task<T> TransactAsync<T>(Func<Task<T>> work);

    Task<Account?> FindByUsernameAsync(string username);
    Task<Account?> FindByIdAsync(int id);
    Task<IReadOnlyList<Account>> ListAccountsAsync();
    /// <returns>false nếu tên đăng nhập đã tồn tại.</returns>
    Task<bool> AddAccountAsync(Account account);
    Task UpdateAccountAsync(Account account);

    // Save*: Id = 0 thì thêm mới, ngược lại cập nhật. Trả về Id.
    Task<IReadOnlyList<BilliardTable>> ListTablesAsync();
    Task<int> SaveTableAsync(BilliardTable table);
    Task<IReadOnlyList<Product>> ListProductsAsync();
    Task<int> SaveProductAsync(Product product);
    Task<IReadOnlyList<PlaySession>> ListSessionsAsync();
    Task<int> SaveSessionAsync(PlaySession session);
    Task<IReadOnlyList<OrderLine>> ListLinesAsync();
    Task<int> SaveLineAsync(OrderLine line);
    Task<IReadOnlyList<Invoice>> ListInvoicesAsync();
    Task<int> SaveInvoiceAsync(Invoice invoice);
    Task<IReadOnlyList<Shift>> ListShiftsAsync();
    Task<int> SaveShiftAsync(Shift shift);
    Task<IReadOnlyList<AuditEntry>> ListAuditAsync();
    Task<AuditEntry?> LastAuditAsync();
    Task AddAuditAsync(AuditEntry entry);
}
