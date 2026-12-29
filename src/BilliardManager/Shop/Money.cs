using System.Globalization;

namespace BilliardManager.Shop;

public static class Money
{
    public static string Format(decimal value) =>
        value.ToString("#,##0", CultureInfo.InvariantCulture).Replace(',', '.') + " đ";
}

/// <summary>Database lưu giờ UTC; màn hình hiển thị giờ Việt Nam.</summary>
public static class LocalTime
{
    private static readonly TimeSpan Offset = TimeSpan.FromHours(7);
    public static string Format(DateTimeOffset t) => t.ToOffset(Offset).ToString("dd/MM/yyyy HH:mm");
    public static DateOnly Date(DateTimeOffset t) => DateOnly.FromDateTime(t.ToOffset(Offset).DateTime);
}
