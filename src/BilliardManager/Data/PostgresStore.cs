using System.Data.Common;
using BilliardManager.Security;
using BilliardManager.Shop;

namespace BilliardManager.Data;

/// <summary>Mọi giá trị đều truyền qua tham số ($1, $2...), không ghép chuỗi SQL.</summary>
public class PostgresStore(DbDataSource db) : IStore
{
    private const string AccountColumns =
        "id, username, full_name, password_hash, role, is_active, must_change_password, " +
        "failed_attempts, locked_until, security_stamp, totp_secret, totp_last_step";

    // Giao dịch đang mở của luồng xử lý hiện tại (nếu có).
    private readonly AsyncLocal<DbTransaction?> _tx = new();

    public async Task<T> TransactAsync<T>(Func<Task<T>> work)
    {
        await using var connection = await db.OpenConnectionAsync();
        await using var tx = await connection.BeginTransactionAsync();
        _tx.Value = tx;
        try
        {
            var result = await work();
            await tx.CommitAsync();
            return result;
        }
        finally { _tx.Value = null; } // thoát mà chưa commit thì giao dịch tự rollback
    }

    public async Task CreateSchemaAsync()
    {
        using var stream = typeof(PostgresStore).Assembly.GetManifestResourceStream("schema.sql")!;
        using var reader = new StreamReader(stream);
        await using var cmd = db.CreateCommand(await reader.ReadToEndAsync());
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<Account?> FindByUsernameAsync(string username) =>
        (await QueryAsync($"SELECT {AccountColumns} FROM accounts WHERE lower(username) = lower($1)",
            ReadAccount, username)).SingleOrDefault();

    public async Task<Account?> FindByIdAsync(int id) =>
        (await QueryAsync($"SELECT {AccountColumns} FROM accounts WHERE id = $1", ReadAccount, id))
            .SingleOrDefault();

    public async Task<IReadOnlyList<Account>> ListAccountsAsync() =>
        await QueryAsync($"SELECT {AccountColumns} FROM accounts ORDER BY id", ReadAccount);

    public async Task<bool> AddAccountAsync(Account a)
    {
        await using var cmd = Command(
            "INSERT INTO accounts (username, full_name, password_hash, role, is_active, " +
            "must_change_password, security_stamp) VALUES ($1, $2, $3, $4, $5, $6, $7) " +
            "ON CONFLICT DO NOTHING RETURNING id",
            a.Username, a.FullName, a.PasswordHash, (short)a.Role, a.IsActive,
            a.MustChangePassword, a.SecurityStamp);
        if (await cmd.ExecuteScalarAsync() is not int id) return false;
        a.Id = id;
        return true;
    }

    public async Task UpdateAccountAsync(Account a)
    {
        await using var cmd = Command(
            "UPDATE accounts SET full_name = $1, password_hash = $2, role = $3, is_active = $4, " +
            "must_change_password = $5, failed_attempts = $6, locked_until = $7, " +
            "security_stamp = $8, totp_secret = $10, totp_last_step = $11 WHERE id = $9",
            a.FullName, a.PasswordHash, (short)a.Role, a.IsActive, a.MustChangePassword,
            a.FailedAttempts, a.LockedUntil, a.SecurityStamp, a.Id, (object?)a.TotpSecret ?? DBNull.Value, a.TotpLastStep);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<IReadOnlyList<BilliardTable>> ListTablesAsync() =>
        await QueryAsync("SELECT id, name, type, price_per_hour, status FROM billiard_tables ORDER BY id",
            r => new BilliardTable(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetDecimal(3),
                r.GetString(4) == "Bảo trì"));

    public Task<int> SaveTableAsync(BilliardTable t) => SaveAsync("billiard_tables", t.Id,
        ["name", "type", "price_per_hour", "status"],
        [t.Name, t.Type, t.PricePerHour, t.Maintenance ? "Bảo trì" : "Trống"]);

    public async Task<IReadOnlyList<Product>> ListProductsAsync() =>
        await QueryAsync("SELECT id, name, unit, price, stock, is_active FROM products ORDER BY id",
            r => new Product(r.GetInt32(0), r.GetString(1), r.GetString(2), r.GetDecimal(3), r.GetInt32(4),
                r.GetBoolean(5)));

    public Task<int> SaveProductAsync(Product p) => SaveAsync("products", p.Id,
        ["name", "unit", "price", "stock", "is_active"], [p.Name, p.Unit, p.Price, p.Stock, p.IsActive]);

    public async Task<IReadOnlyList<PlaySession>> ListSessionsAsync() =>
        await QueryAsync("SELECT id, table_id, opened_by, started_at, price_per_hour, ended_at FROM play_sessions ORDER BY id",
            r => new PlaySession(r.GetInt32(0), r.GetInt32(1), r.GetInt32(2), Time(r, 3), r.GetDecimal(4),
                NullableTime(r, 5)));

    public Task<int> SaveSessionAsync(PlaySession s) => SaveAsync("play_sessions", s.Id,
        ["table_id", "opened_by", "started_at", "price_per_hour", "ended_at"],
        [s.TableId, s.OpenedBy, s.StartedAt, s.PricePerHour, s.EndedAt]);

    public async Task<IReadOnlyList<OrderLine>> ListLinesAsync() =>
        await QueryAsync("SELECT id, session_id, product_id, product_name, unit_price, quantity, removed FROM order_lines ORDER BY id",
            r => new OrderLine(r.GetInt32(0), r.GetInt32(1), r.GetInt32(2), r.GetString(3), r.GetDecimal(4),
                r.GetInt32(5), r.GetBoolean(6)));

    public Task<int> SaveLineAsync(OrderLine l) => SaveAsync("order_lines", l.Id,
        ["session_id", "product_id", "product_name", "unit_price", "quantity", "removed"],
        [l.SessionId, l.ProductId, l.ProductName, l.UnitPrice, l.Quantity, l.Removed]);

    public async Task<IReadOnlyList<Invoice>> ListInvoicesAsync() =>
        await QueryAsync("SELECT id, session_id, table_name, created_by, shift_id, created_at, hour_amount, " +
            "service_amount, discount, discount_reason, method, status, void_reason, void_requested_by, " +
            "void_decided_by FROM invoices ORDER BY id",
            r => new Invoice(r.GetInt32(0), r.GetInt32(1), r.GetString(2), r.GetInt32(3), r.GetInt32(4), Time(r, 5),
                r.GetDecimal(6), r.GetDecimal(7), r.GetDecimal(8), r.GetString(9), (PaymentMethod)r.GetInt16(10),
                (InvoiceStatus)r.GetInt16(11), r.GetString(12), NullableInt(r, 13), NullableInt(r, 14)));

    public Task<int> SaveInvoiceAsync(Invoice i) => SaveAsync("invoices", i.Id,
        ["session_id", "table_name", "created_by", "shift_id", "created_at", "hour_amount", "service_amount",
         "discount", "discount_reason", "method", "status", "void_reason", "void_requested_by", "void_decided_by"],
        [i.SessionId, i.TableName, i.CreatedBy, i.ShiftId, i.CreatedAt, i.HourAmount, i.ServiceAmount,
         i.Discount, i.DiscountReason, (short)i.Method, (short)i.Status, i.VoidReason, i.VoidRequestedBy, i.VoidDecidedBy]);

    public async Task<IReadOnlyList<Shift>> ListShiftsAsync() =>
        await QueryAsync("SELECT id, user_id, opened_at, opening_cash, closed_at, expected_cash, counted_cash FROM shifts ORDER BY id",
            r => new Shift(r.GetInt32(0), r.GetInt32(1), Time(r, 2), r.GetDecimal(3), NullableTime(r, 4),
                r.IsDBNull(5) ? null : r.GetDecimal(5), r.IsDBNull(6) ? null : r.GetDecimal(6)));

    public Task<int> SaveShiftAsync(Shift s) => SaveAsync("shifts", s.Id,
        ["user_id", "opened_at", "opening_cash", "closed_at", "expected_cash", "counted_cash"],
        [s.UserId, s.OpenedAt, s.OpeningCash, s.ClosedAt, s.ExpectedCash, s.CountedCash]);

    private const string AuditColumns = "id, at, user_id, username, action, detail, previous_hash, hash";

    public async Task<IReadOnlyList<AuditEntry>> ListAuditAsync() =>
        await QueryAsync($"SELECT {AuditColumns} FROM audit_log ORDER BY id", ReadAudit);

    public async Task<AuditEntry?> LastAuditAsync() =>
        (await QueryAsync($"SELECT {AuditColumns} FROM audit_log ORDER BY id DESC LIMIT 1", ReadAudit))
            .SingleOrDefault();

    public async Task AddAuditAsync(AuditEntry e) => await SaveAsync("audit_log", 0,
        ["at", "user_id", "username", "action", "detail", "previous_hash", "hash"],
        [e.At, e.UserId, e.Username, e.Action, e.Detail, e.PreviousHash, e.Hash]);

    private static AuditEntry ReadAudit(DbDataReader r) => new(r.GetInt32(0), Time(r, 1), NullableInt(r, 2),
        r.GetString(3), r.GetString(4), r.GetString(5), r.GetString(6), r.GetString(7));

    private static DateTimeOffset Time(DbDataReader r, int i) => r.GetFieldValue<DateTimeOffset>(i);
    private static DateTimeOffset? NullableTime(DbDataReader r, int i) => r.IsDBNull(i) ? null : Time(r, i);
    private static int? NullableInt(DbDataReader r, int i) => r.IsDBNull(i) ? null : r.GetInt32(i);

    /// <summary>Tên bảng và cột là hằng số trong mã nguồn; chỉ giá trị mới đến từ người dùng.</summary>
    private async Task<int> SaveAsync(string table, int id, string[] columns, object?[] values)
    {
        var sql = id == 0
            ? $"INSERT INTO {table} ({string.Join(", ", columns)}) VALUES " +
              $"({string.Join(", ", columns.Select((_, i) => $"${i + 1}"))}) RETURNING id"
            : $"UPDATE {table} SET {string.Join(", ", columns.Select((c, i) => $"{c} = ${i + 1}"))} " +
              $"WHERE id = ${columns.Length + 1} RETURNING id";
        await using var cmd = Command(sql, id == 0 ? values : [.. values, id]);
        return (int)(await cmd.ExecuteScalarAsync())!;
    }

    private static Account ReadAccount(DbDataReader r) => new()
    {
        Id = r.GetInt32(0),
        TotpSecret = r.IsDBNull(10) ? null : r.GetString(10),
        TotpLastStep = r.GetInt64(11),
        Username = r.GetString(1),
        FullName = r.GetString(2),
        PasswordHash = r.GetString(3),
        Role = (Role)r.GetInt16(4),
        IsActive = r.GetBoolean(5),
        MustChangePassword = r.GetBoolean(6),
        FailedAttempts = r.GetInt32(7),
        LockedUntil = r.IsDBNull(8) ? null : r.GetFieldValue<DateTimeOffset>(8),
        SecurityStamp = r.GetString(9)
    };

    private DbCommand Command(string sql, params object?[] values)
    {
        DbCommand cmd;
        if (_tx.Value is { } tx)
        {
            cmd = tx.Connection!.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = sql;
        }
        else cmd = db.CreateCommand(sql);
        foreach (var value in values)
        {
            var p = cmd.CreateParameter();
            p.Value = value ?? DBNull.Value;
            cmd.Parameters.Add(p);
        }
        return cmd;
    }

    private async Task<List<T>> QueryAsync<T>(string sql, Func<DbDataReader, T> map, params object?[] values)
    {
        await using var cmd = Command(sql, values);
        await using var reader = await cmd.ExecuteReaderAsync();
        var list = new List<T>();
        while (await reader.ReadAsync()) list.Add(map(reader));
        return list;
    }
}
