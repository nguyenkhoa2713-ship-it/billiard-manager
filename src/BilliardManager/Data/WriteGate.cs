namespace BilliardManager.Data;

/// <summary>
/// Xếp hàng mọi thao tác ghi: chống ghi đè khi bấm đồng thời và giữ chuỗi nhật ký liền mạch.
/// Đủ cho một máy chủ; chạy nhiều máy chủ thì phải khóa ở database.
/// </summary>
public class WriteGate(IStore store)
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<T> RunAsync<T>(Func<Task<T>> work)
    {
        await _gate.WaitAsync();
        try { return await store.TransactAsync(work); }
        finally { _gate.Release(); }
    }
}
