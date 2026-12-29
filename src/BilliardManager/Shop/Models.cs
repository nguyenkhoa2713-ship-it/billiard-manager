namespace BilliardManager.Shop;

public record BilliardTable(int Id, string Name, string Type, decimal PricePerHour, bool Maintenance);

public record Product(int Id, string Name, string Unit, decimal Price, int Stock, bool IsActive);

/// <summary>Phiên chơi. Đơn giá được chụp lại lúc mở bàn để đổi giá sau này không ảnh hưởng.</summary>
public record PlaySession(int Id, int TableId, int OpenedBy, DateTimeOffset StartedAt, decimal PricePerHour,
    DateTimeOffset? EndedAt);

public record OrderLine(int Id, int SessionId, int ProductId, string ProductName, decimal UnitPrice, int Quantity,
    bool Removed);

public enum PaymentMethod { Cash, Transfer }

public enum InvoiceStatus { Paid, VoidRequested, Voided }

public record Invoice(int Id, int SessionId, string TableName, int CreatedBy, int ShiftId, DateTimeOffset CreatedAt,
    decimal HourAmount, decimal ServiceAmount, decimal Discount, string DiscountReason, PaymentMethod Method,
    InvoiceStatus Status, string VoidReason, int? VoidRequestedBy, int? VoidDecidedBy)
{
    public decimal Total => HourAmount + ServiceAmount - Discount;
}

public record Shift(int Id, int UserId, DateTimeOffset OpenedAt, decimal OpeningCash, DateTimeOffset? ClosedAt,
    decimal? ExpectedCash, decimal? CountedCash);

public record AuditEntry(int Id, DateTimeOffset At, int? UserId, string Username, string Action, string Detail,
    string PreviousHash, string Hash);
