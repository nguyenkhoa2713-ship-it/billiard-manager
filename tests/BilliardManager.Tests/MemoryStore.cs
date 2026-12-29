using BilliardManager.Data;
using BilliardManager.Security;
using BilliardManager.Shop;

/// <summary>Database giả trong bộ nhớ, trả về bản sao và hoàn tác khi giao dịch lỗi.</summary>
class MemoryStore : IStore
{
    private List<Account> _accounts = [];
    private List<BilliardTable> _tables = [new(1, "Bàn Pool 1", "Pool", 60000, false), new(2, "Bàn Pool 2", "Pool", 60000, false)];
    private List<Product> _products = [new(1, "Sting dâu", "Lon", 15000, 100, true)];
    private List<PlaySession> _sessions = [];
    private List<OrderLine> _lines = [];
    private List<Invoice> _invoices = [];
    private List<Shift> _shifts = [];
    private List<AuditEntry> _audit = [];

    public async Task<T> TransactAsync<T>(Func<Task<T>> work)
    {
        var snapshot = (_accounts.Select(Copy).ToList(), _tables.ToList(), _products.ToList(), _sessions.ToList(),
            _lines.ToList(), _invoices.ToList(), _shifts.ToList(), _audit.ToList());
        try { return await work(); }
        catch
        {
            (_accounts, _tables, _products, _sessions, _lines, _invoices, _shifts, _audit) = snapshot;
            throw;
        }
    }

    private static Account Copy(Account a) => new()
    {
        TotpSecret = a.TotpSecret, TotpLastStep = a.TotpLastStep,
        Id = a.Id, Username = a.Username, FullName = a.FullName, PasswordHash = a.PasswordHash,
        Role = a.Role, IsActive = a.IsActive, MustChangePassword = a.MustChangePassword,
        FailedAttempts = a.FailedAttempts, LockedUntil = a.LockedUntil, SecurityStamp = a.SecurityStamp
    };

    private Account? Find(Func<Account, bool> match) => _accounts.Where(match).Select(Copy).FirstOrDefault();
    public Task<Account?> FindByUsernameAsync(string u) =>
        Task.FromResult(Find(a => a.Username.Equals(u, StringComparison.OrdinalIgnoreCase)));
    public Task<Account?> FindByIdAsync(int id) => Task.FromResult(Find(a => a.Id == id));
    public Task<IReadOnlyList<Account>> ListAccountsAsync() =>
        Task.FromResult<IReadOnlyList<Account>>(_accounts.Select(Copy).ToList());
    public Task<bool> AddAccountAsync(Account a)
    {
        if (_accounts.Any(x => x.Username.Equals(a.Username, StringComparison.OrdinalIgnoreCase)))
            return Task.FromResult(false);
        a.Id = _accounts.Count + 1;
        _accounts.Add(Copy(a));
        return Task.FromResult(true);
    }
    public Task UpdateAccountAsync(Account a) { _accounts[a.Id - 1] = Copy(a); return Task.CompletedTask; }

    private static Task<IReadOnlyList<T>> List<T>(List<T> items) => Task.FromResult<IReadOnlyList<T>>(items.ToList());

    // Id = thứ tự trong danh sách (không có thao tác xóa).
    private static Task<int> Save<T>(List<T> items, int id, T item, Func<int, T> withId)
    {
        if (id == 0) { id = items.Count + 1; items.Add(withId(id)); }
        else items[id - 1] = item;
        return Task.FromResult(id);
    }

    public Task<IReadOnlyList<BilliardTable>> ListTablesAsync() => List(_tables);
    public Task<int> SaveTableAsync(BilliardTable x) => Save(_tables, x.Id, x, id => x with { Id = id });
    public Task<IReadOnlyList<Product>> ListProductsAsync() => List(_products);
    public Task<int> SaveProductAsync(Product x) => Save(_products, x.Id, x, id => x with { Id = id });
    public Task<IReadOnlyList<PlaySession>> ListSessionsAsync() => List(_sessions);
    public Task<int> SaveSessionAsync(PlaySession x) => Save(_sessions, x.Id, x, id => x with { Id = id });
    public Task<IReadOnlyList<OrderLine>> ListLinesAsync() => List(_lines);
    public Task<int> SaveLineAsync(OrderLine x) => Save(_lines, x.Id, x, id => x with { Id = id });
    public Task<IReadOnlyList<Invoice>> ListInvoicesAsync() => List(_invoices);
    public Task<int> SaveInvoiceAsync(Invoice x) => Save(_invoices, x.Id, x, id => x with { Id = id });
    public Task<IReadOnlyList<Shift>> ListShiftsAsync() => List(_shifts);
    public Task<int> SaveShiftAsync(Shift x) => Save(_shifts, x.Id, x, id => x with { Id = id });
    public Task<IReadOnlyList<AuditEntry>> ListAuditAsync() => List(_audit);
    public Task<AuditEntry?> LastAuditAsync() => Task.FromResult(_audit.LastOrDefault());
    public Task AddAuditAsync(AuditEntry e) { _audit.Add(e with { Id = _audit.Count + 1 }); return Task.CompletedTask; }

    /// <summary>Giả lập kẻ sửa thẳng database.</summary>
    public void Tamper(int id, string detail) => _audit[id - 1] = _audit[id - 1] with { Detail = detail };
}
