using System.Buffers.Binary;
using System.Security.Cryptography;

namespace BilliardManager.Security;

/// <summary>Mã xác thực một lần theo thời gian (RFC 6238: HMAC-SHA1, 6 số, 30 giây).</summary>
public static class Totp
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    // 32 ký tự Base32 = 160 bit ngẫu nhiên.
    public static string NewSecret() => new(RandomNumberGenerator.GetItems<char>(Alphabet, 32));

    public static long Step(DateTimeOffset at) => at.ToUnixTimeSeconds() / 30;

    public static string Code(string secret, long step)
    {
        var key = new List<byte>();
        int buffer = 0, bits = 0;
        foreach (var c in secret)
        {
            buffer = ((buffer << 5) | Alphabet.IndexOf(c)) & 0xFFFF;
            if ((bits += 5) >= 8) key.Add((byte)(buffer >> (bits -= 8)));
        }
        var counter = new byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        var hash = HMACSHA1.HashData(key.ToArray(), counter);
        var value = BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(hash[^1] & 15)) & int.MaxValue;
        return (value % 1_000_000).ToString("D6");
    }

    /// <summary>Trả về bước thời gian khớp (lệch tối đa 1 bước) và mới hơn lần đã dùng, nếu không thì null.</summary>
    public static long? Match(string secret, string? code, DateTimeOffset now, long lastUsed)
    {
        for (var step = Step(now) - 1; step <= Step(now) + 1; step++)
            if (step > lastUsed && code?.Replace(" ", "") == Code(secret, step)) return step;
        return null;
    }
}
