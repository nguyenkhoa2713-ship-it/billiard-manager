using BilliardManager.Security;

namespace BilliardManager.Shop;

public record Bill(int Minutes, decimal HourAmount, decimal ServiceAmount, decimal Discount)
{
    public decimal Total => HourAmount + ServiceAmount - Discount;
}

public static class Billing
{
    /// <summary>Mức giảm giá tối đa (%) theo vai trò.</summary>
    public static int MaxDiscountPercent(Role role) => role switch
    {
        Role.Staff => 10,
        Role.Manager or Role.Admin => 30,
        _ => 0
    };

    /// <summary>Tính theo phút (làm tròn lên), tiền giờ làm tròn lên 1.000 đ.</summary>
    public static Bill Calculate(PlaySession s, IEnumerable<OrderLine> lines, DateTimeOffset now, int discountPercent)
    {
        var minutes = Math.Max(1, (int)Math.Ceiling((now - s.StartedAt).TotalMinutes));
        var hour = Math.Ceiling(s.PricePerHour * minutes / 60 / 1000) * 1000;
        var service = lines.Where(l => l.SessionId == s.Id && !l.Removed).Sum(l => l.UnitPrice * l.Quantity);
        var discount = Math.Floor((hour + service) * discountPercent / 100);
        return new Bill(minutes, hour, service, discount);
    }
}
