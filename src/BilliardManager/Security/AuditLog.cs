using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BilliardManager.Data;
using BilliardManager.Shop;

namespace BilliardManager.Security;

/// <summary>
/// Nhật ký nối chuỗi: mỗi dòng ký HMAC cả nội dung lẫn mã của dòng trước, nên sửa hoặc xóa
/// một dòng ở giữa sẽ bị phát hiện. Khóa nằm ngoài database. Chỉ gọi bên trong WriteGate.
/// </summary>
public class AuditLog(IStore store, TimeProvider clock, byte[] key)
{
    public async Task AddAsync(Account? actor, string action, string detail)
    {
        var previous = (await store.LastAuditAsync())?.Hash ?? "";
        // Cắt về mili giây để database đọc lại đúng giá trị đã ký.
        var at = DateTimeOffset.FromUnixTimeMilliseconds(clock.GetUtcNow().ToUnixTimeMilliseconds());
        var entry = new AuditEntry(0, at, actor?.Id, actor?.Username ?? "hệ thống", action, detail, previous, "");
        await store.AddAuditAsync(entry with { Hash = Sign(entry) });
    }

    /// <returns>Id của dòng đầu tiên bị sai, hoặc null nếu chuỗi nguyên vẹn.</returns>
    public async Task<int?> FindTamperedAsync()
    {
        var previous = "";
        foreach (var e in await store.ListAuditAsync())
        {
            if (e.PreviousHash != previous || e.Hash != Sign(e)) return e.Id;
            previous = e.Hash;
        }
        return null;
    }

    private string Sign(AuditEntry e)
    {
        var data = JsonSerializer.Serialize(new object?[]
            { e.PreviousHash, e.At.ToUnixTimeMilliseconds(), e.UserId, e.Username, e.Action, e.Detail });
        return Convert.ToHexString(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(data)));
    }

    public static byte[] LoadKey(string? directory)
    {
        if (string.IsNullOrEmpty(directory)) return RandomNumberGenerator.GetBytes(32);
        var path = Path.Combine(directory, "audit.key");
        if (!File.Exists(path)) File.WriteAllBytes(path, RandomNumberGenerator.GetBytes(32));
        return File.ReadAllBytes(path);
    }
}
