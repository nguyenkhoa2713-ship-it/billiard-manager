using BilliardManager.Data;
using BilliardManager.Security;

namespace BilliardManager.Shop;

/// <summary>
/// Toàn bộ nghiệp vụ quán. Mỗi thao tác đọc lại người thực hiện từ database, kiểm tra quyền,
/// ghi dữ liệu và nhật ký trong cùng một giao dịch. Giá trị trả về là thông báo lỗi (null = thành công).
/// </summary>
public class ShopService(IStore store, WriteGate gate, AuditLog audit, TimeProvider clock)
{
    private const string Denied = "Bạn không có quyền thực hiện thao tác này.";

    private DateTimeOffset Now => clock.GetUtcNow();

    private Task<string?> Run(int actorId, Permission permission, Func<Account, Task<string?>> work) =>
        gate.RunAsync(async () =>
            await store.FindByIdAsync(actorId) is { IsActive: true } actor && Permissions.Allows(actor.Role, permission)
                ? await work(actor)
                : Denied);

    private static bool BadText(string? s) => string.IsNullOrWhiteSpace(s) || s.Length > 200;

    private async Task<PlaySession?> OpenSession(int id) =>
        (await store.ListSessionsAsync()).FirstOrDefault(s => s.Id == id && s.EndedAt is null);

    private async Task<Shift?> OpenShift(int userId) =>
        (await store.ListShiftsAsync()).FirstOrDefault(s => s.UserId == userId && s.ClosedAt is null);

    // ---------- Phiên chơi ----------

    public Task<string?> OpenTableAsync(int actorId, int tableId) => Run(actorId, Permission.OperateTables, async actor =>
    {
        var table = (await store.ListTablesAsync()).FirstOrDefault(t => t.Id == tableId);
        if (table is null || table.Maintenance) return "Bàn không sẵn sàng.";
        if ((await store.ListSessionsAsync()).Any(s => s.TableId == tableId && s.EndedAt is null))
            return "Bàn đang có khách.";
        await store.SaveSessionAsync(new PlaySession(0, tableId, actor.Id, Now, table.PricePerHour, null));
        await audit.AddAsync(actor, "Mở bàn", table.Name);
        return null;
    });

    public Task<string?> AddItemAsync(int actorId, int sessionId, int productId, int quantity) =>
        Run(actorId, Permission.OperateTables, async actor =>
    {
        if (quantity is < 1 or > 100) return "Số lượng phải từ 1 đến 100.";
        if (await OpenSession(sessionId) is null) return "Phiên đã đóng.";
        var product = (await store.ListProductsAsync()).FirstOrDefault(p => p.Id == productId && p.IsActive);
        if (product is null) return "Không tìm thấy món.";
        if (product.Stock < quantity) return $"Chỉ còn {product.Stock} {product.Unit}.";
        await store.SaveProductAsync(product with { Stock = product.Stock - quantity });
        await store.SaveLineAsync(new OrderLine(0, sessionId, product.Id, product.Name, product.Price, quantity, false));
        await audit.AddAsync(actor, "Gọi món", $"Phiên #{sessionId}: {quantity} × {product.Name}");
        return null;
    });

    /// <summary>Hủy món đã gọi cần quản lý, vì đây là cách dễ nhất để rút tiền khỏi hóa đơn.</summary>
    public Task<string?> RemoveItemAsync(int actorId, int lineId, string? reason) =>
        Run(actorId, Permission.VoidInvoice, async actor =>
    {
        if (BadText(reason)) return "Cần nhập lý do (tối đa 200 ký tự).";
        var line = (await store.ListLinesAsync()).FirstOrDefault(l => l.Id == lineId && !l.Removed);
        if (line is null || await OpenSession(line.SessionId) is null) return "Không hủy được món này.";
        await store.SaveLineAsync(line with { Removed = true });
        await ReturnStock(line);
        await audit.AddAsync(actor, "Hủy món", $"Phiên #{line.SessionId}: {line.Quantity} × {line.ProductName}. Lý do: {reason}");
        return null;
    });

    public Task<string?> CancelSessionAsync(int actorId, int sessionId, string? reason) =>
        Run(actorId, Permission.VoidInvoice, async actor =>
    {
        if (BadText(reason)) return "Cần nhập lý do (tối đa 200 ký tự).";
        if (await OpenSession(sessionId) is not { } session) return "Phiên đã đóng.";
        foreach (var line in (await store.ListLinesAsync()).Where(l => l.SessionId == sessionId && !l.Removed))
        {
            await store.SaveLineAsync(line with { Removed = true });
            await ReturnStock(line);
        }
        await store.SaveSessionAsync(session with { EndedAt = Now });
        await audit.AddAsync(actor, "Hủy phiên", $"Phiên #{sessionId}. Lý do: {reason}");
        return null;
    });

    private async Task ReturnStock(OrderLine line)
    {
        var product = (await store.ListProductsAsync()).First(p => p.Id == line.ProductId);
        await store.SaveProductAsync(product with { Stock = product.Stock + line.Quantity });
    }

    /// <summary>Số tiền luôn tính lại ở máy chủ, không nhận từ trình duyệt.</summary>
    public Task<string?> PayAsync(int actorId, int sessionId, PaymentMethod method, int discountPercent, string? reason) =>
        Run(actorId, Permission.OperateTables, async actor =>
    {
        if (!Enum.IsDefined(method)) return "Phương thức thanh toán không hợp lệ.";
        var max = Billing.MaxDiscountPercent(actor.Role);
        if (discountPercent < 0 || discountPercent > max) return $"Bạn chỉ được giảm tối đa {max}%.";
        if (discountPercent > 0 && BadText(reason)) return "Giảm giá phải có lý do (tối đa 200 ký tự).";
        if (await OpenShift(actor.Id) is not { } shift) return "Bạn cần mở ca trước khi thu tiền.";
        if (await OpenSession(sessionId) is not { } session) return "Phiên đã đóng.";

        var now = Now;
        var bill = Billing.Calculate(session, await store.ListLinesAsync(), now, discountPercent);
        var table = (await store.ListTablesAsync()).First(t => t.Id == session.TableId);
        await store.SaveSessionAsync(session with { EndedAt = now });
        var id = await store.SaveInvoiceAsync(new Invoice(0, session.Id, table.Name, actor.Id, shift.Id, now,
            bill.HourAmount, bill.ServiceAmount, bill.Discount, discountPercent > 0 ? reason!.Trim() : "",
            method, InvoiceStatus.Paid, "", null, null));
        await audit.AddAsync(actor, "Thanh toán",
            $"Hóa đơn #{id}, {table.Name}, {Money.Format(bill.Total)}, giảm {discountPercent}%");
        return null;
    });

    // ---------- Hủy hóa đơn: một người đề nghị, người khác duyệt ----------

    public Task<string?> RequestVoidAsync(int actorId, int invoiceId, string? reason) =>
        Run(actorId, Permission.OperateTables, async actor =>
    {
        if (BadText(reason)) return "Cần nhập lý do (tối đa 200 ký tự).";
        var invoice = (await store.ListInvoicesAsync()).FirstOrDefault(i => i.Id == invoiceId);
        if (invoice is not { Status: InvoiceStatus.Paid }) return "Hóa đơn không thể đề nghị hủy.";
        if (invoice.CreatedBy != actor.Id && !Permissions.Allows(actor.Role, Permission.VoidInvoice))
            return "Bạn chỉ được đề nghị hủy hóa đơn do mình lập.";
        await store.SaveInvoiceAsync(invoice with
        {
            Status = InvoiceStatus.VoidRequested, VoidReason = reason!.Trim(),
            VoidRequestedBy = actor.Id, VoidDecidedBy = null
        });
        await audit.AddAsync(actor, "Đề nghị hủy hóa đơn", $"#{invoiceId}. Lý do: {reason}");
        return null;
    });

    public Task<string?> DecideVoidAsync(int actorId, int invoiceId, bool approve) =>
        Run(actorId, Permission.VoidInvoice, async actor =>
    {
        var invoice = (await store.ListInvoicesAsync()).FirstOrDefault(i => i.Id == invoiceId);
        if (invoice is not { Status: InvoiceStatus.VoidRequested }) return "Không có đề nghị hủy nào đang chờ.";
        if (actor.Id == invoice.VoidRequestedBy || actor.Id == invoice.CreatedBy)
            return "Người lập hoặc người đề nghị không được tự duyệt.";
        await store.SaveInvoiceAsync(invoice with
        {
            Status = approve ? InvoiceStatus.Voided : InvoiceStatus.Paid, VoidDecidedBy = actor.Id
        });
        await audit.AddAsync(actor, approve ? "Duyệt hủy hóa đơn" : "Từ chối hủy hóa đơn",
            $"#{invoiceId}, {Money.Format(invoice.Total)}");
        return null;
    });

    // ---------- Ca làm việc ----------

    public Task<string?> OpenShiftAsync(int actorId, decimal openingCash) =>
        Run(actorId, Permission.OperateTables, async actor =>
    {
        if (openingCash is < 0 or > 1_000_000_000) return "Số tiền không hợp lệ.";
        if (await OpenShift(actor.Id) is not null) return "Bạn đang có ca mở.";
        await store.SaveShiftAsync(new Shift(0, actor.Id, Now, openingCash, null, null, null));
        await audit.AddAsync(actor, "Mở ca", $"Tiền đầu ca {Money.Format(openingCash)}");
        return null;
    });

    /// <summary>Đếm mù: nhân viên nhập số tiền đếm được trước khi biết hệ thống tính ra bao nhiêu.</summary>
    public Task<string?> CloseShiftAsync(int actorId, decimal countedCash) =>
        Run(actorId, Permission.OperateTables, async actor =>
    {
        if (countedCash is < 0 or > 1_000_000_000) return "Số tiền không hợp lệ.";
        if (await OpenShift(actor.Id) is not { } shift) return "Bạn chưa mở ca.";
        var expected = shift.OpeningCash + (await store.ListInvoicesAsync())
            .Where(i => i.ShiftId == shift.Id && i.Method == PaymentMethod.Cash && i.Status != InvoiceStatus.Voided)
            .Sum(i => i.Total);
        await store.SaveShiftAsync(shift with { ClosedAt = Now, ExpectedCash = expected, CountedCash = countedCash });
        await audit.AddAsync(actor, "Chốt ca",
            $"Ca #{shift.Id}: đếm {Money.Format(countedCash)}, hệ thống {Money.Format(expected)}, lệch {Money.Format(countedCash - expected)}");
        return null;
    });

    // ---------- Danh mục ----------

    public Task<string?> SaveProductAsync(int actorId, Product input) => Run(actorId, Permission.ManageCatalog, async actor =>
    {
        var name = input.Name?.Trim() ?? "";
        var unit = input.Unit?.Trim() ?? "";
        if (name.Length is 0 or > 100 || unit.Length is 0 or > 20) return "Tên hoặc đơn vị không hợp lệ.";
        if (input.Price is <= 0 or > 100_000_000 || input.Stock is < 0 or > 1_000_000) return "Giá hoặc tồn kho không hợp lệ.";
        var all = await store.ListProductsAsync();
        if (input.Id != 0 && all.All(p => p.Id != input.Id)) return "Không tìm thấy món.";
        if (all.Any(p => p.Id != input.Id && p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) return "Tên món đã tồn tại.";
        var old = all.FirstOrDefault(p => p.Id == input.Id);
        await store.SaveProductAsync(input with { Name = name, Unit = unit });
        await audit.AddAsync(actor, old is null ? "Thêm món" : "Sửa món",
            $"{name}: giá {Money.Format(old?.Price ?? 0)} → {Money.Format(input.Price)}, tồn {old?.Stock ?? 0} → {input.Stock}");
        return null;
    });

    public Task<string?> SaveTableAsync(int actorId, BilliardTable input) => Run(actorId, Permission.ManageCatalog, async actor =>
    {
        var name = input.Name?.Trim() ?? "";
        var type = input.Type?.Trim() ?? "";
        if (name.Length is 0 or > 100 || type.Length is 0 or > 20) return "Tên hoặc loại bàn không hợp lệ.";
        if (input.PricePerHour is <= 0 or > 10_000_000) return "Đơn giá không hợp lệ.";
        var all = await store.ListTablesAsync();
        if (input.Id != 0 && all.All(t => t.Id != input.Id)) return "Không tìm thấy bàn.";
        if (all.Any(t => t.Id != input.Id && t.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) return "Tên bàn đã tồn tại.";
        var old = all.FirstOrDefault(t => t.Id == input.Id);
        await store.SaveTableAsync(input with { Name = name, Type = type });
        await audit.AddAsync(actor, old is null ? "Thêm bàn" : "Sửa bàn",
            $"{name}: {Money.Format(old?.PricePerHour ?? 0)} → {Money.Format(input.PricePerHour)}{(input.Maintenance ? ", bảo trì" : "")}");
        return null;
    });
}
