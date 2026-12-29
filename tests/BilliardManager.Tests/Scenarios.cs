using BilliardManager.Data;
using BilliardManager.Security;
using BilliardManager.Shop;
using Microsoft.AspNetCore.Identity;

static class Scenarios
{
    public static async Task RunAsync(IStore store, Action<bool, string> check, string label)
    {
        void Check(bool ok, string name) => check(ok, $"[{label}] {name}");
        const string Temp = "mat-khau-tam-001";

        var clock = new TestClock { Now = new(2026, 12, 28, 3, 0, 0, TimeSpan.Zero) };
        var gate = new WriteGate(store);
        var audit = new AuditLog(store, clock, new byte[32]);
        var accounts = new AccountService(store, new Authenticator(new PasswordHasher<Account>(), clock), gate, audit);
        var shop = new ShopService(store, gate, audit, clock);

        // ----- Tài khoản -----
        await accounts.EnsureFirstAdminAsync(Temp);
        const int admin = 1;
        Check(await accounts.CreateAsync(admin, "thungan", "Thu Ngân", Role.Staff, Temp) is null, "tạo tài khoản");
        var staff = (await store.FindByUsernameAsync("thungan"))!.Id;
        Check(await accounts.CreateAsync(admin, "THUNGAN", "Trùng", Role.Staff, Temp) is not null, "không trùng tên");
        Check(await accounts.CreateAsync(admin, "a'; drop--", "X", Role.Staff, Temp) is not null, "tên đăng nhập lạ bị từ chối");
        Check(await accounts.CreateAsync(admin, "yeu", "Yếu", Role.Staff, "123456") is not null, "mật khẩu yếu bị từ chối");
        Check(await accounts.CreateAsync(staff, "lau", "Lậu", Role.Admin, Temp) is not null, "nhân viên không tạo được admin");
        var hash = (await store.FindByIdAsync(staff))!.PasswordHash;
        Check(!hash.Contains(Temp) && hash != (await store.FindByIdAsync(admin))!.PasswordHash, "chỉ lưu hash có salt");
        Check(await accounts.SetRoleAsync(staff, admin, Role.Staff) is not null, "nhân viên không đổi được quyền");
        Check(await accounts.SetActiveAsync(admin, admin, false) is not null, "admin không tự khóa mình");
        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => accounts.SignInAsync("thungan", "sai-mat-khau")));
        Check(await accounts.SignInAsync("thungan", Temp) is null, "đoán song song vẫn bị khóa");
        clock.Now += TimeSpan.FromMinutes(16);
        Check(await accounts.SignInAsync("thungan", Temp) is not null, "hết 15 phút đăng nhập lại được");
        Check(!Permissions.Allows((Role)99, Permission.OperateTables), "vai trò lạ bị từ chối");

        // ----- Bán hàng -----
        Task<IReadOnlyList<Invoice>> Invoices() => store.ListInvoicesAsync();
        var table = (await store.ListTablesAsync())[0];
        var product = (await store.ListProductsAsync())[0];
        async Task<int> Stock() => (await store.ListProductsAsync())[0].Stock;
        var stock = await Stock();

        var opened = await Task.WhenAll(shop.OpenTableAsync(staff, table.Id), shop.OpenTableAsync(admin, table.Id));
        Check(opened.Count(e => e is null) == 1, "hai người mở cùng một bàn thì chỉ một người được");
        var session = (await store.ListSessionsAsync()).Single().Id;

        Check(await shop.AddItemAsync(staff, session, product.Id, -5) is not null, "số lượng âm bị từ chối");
        Check(await shop.AddItemAsync(staff, session, product.Id, 100) is null && await Stock() == stock - 100, "gọi món trừ kho");
        Check(await shop.AddItemAsync(staff, session, product.Id, 1) is not null, "không bán quá tồn kho");
        var line = (await store.ListLinesAsync()).Single().Id;
        Check(await shop.RemoveItemAsync(staff, line, "thử") is not null, "nhân viên không tự hủy món");
        Check(await shop.RemoveItemAsync(admin, line, "nhập nhầm") is null && await Stock() == stock, "quản lý hủy món, hoàn kho");
        await shop.AddItemAsync(staff, session, product.Id, 2);

        clock.Now += TimeSpan.FromMinutes(90);
        Check(await shop.PayAsync(staff, session, PaymentMethod.Cash, 0, null) is not null, "chưa mở ca thì không thu được tiền");
        Check(await shop.OpenShiftAsync(staff, 500000) is null, "mở ca");
        Check(await shop.OpenShiftAsync(staff, 0) is not null, "không mở hai ca cùng lúc");
        Check(await shop.PayAsync(staff, session, PaymentMethod.Cash, 50, "quen") is not null, "nhân viên không giảm quá 10%");
        Check(await shop.PayAsync(staff, session, PaymentMethod.Cash, 10, " ") is not null, "giảm giá phải có lý do");
        Check(await shop.PayAsync(staff, session, PaymentMethod.Cash, 10, "khách quen") is null, "thanh toán");
        var invoice = (await Invoices()).Single();
        // 90 phút × 60.000 = 90.000; 2 lon = 30.000; giảm 10% = 12.000
        Check(invoice.HourAmount == 90000 && invoice.ServiceAmount == 30000 && invoice.Total == 108000, "tính tiền đúng");
        Check(await shop.PayAsync(staff, session, PaymentMethod.Cash, 0, null) is not null, "không thu tiền hai lần");

        // ----- Hủy hóa đơn -----
        Check(await shop.DecideVoidAsync(admin, invoice.Id, true) is not null, "không duyệt khi chưa có đề nghị");
        Check(await shop.RequestVoidAsync(staff, invoice.Id, "tính nhầm") is null, "nhân viên đề nghị hủy");
        Check(await shop.DecideVoidAsync(staff, invoice.Id, true) is not null, "nhân viên không tự duyệt");
        Check(await shop.DecideVoidAsync(admin, invoice.Id, false) is null
              && (await Invoices()).Single().Status == InvoiceStatus.Paid, "từ chối thì hóa đơn còn hiệu lực");
        await shop.RequestVoidAsync(admin, invoice.Id, "thử tự duyệt");
        Check(await shop.DecideVoidAsync(admin, invoice.Id, true) is not null, "người đề nghị không được tự duyệt");

        // ----- Chốt ca -----
        Check(await shop.CloseShiftAsync(staff, 600000) is null, "chốt ca");
        var shift = (await store.ListShiftsAsync()).Single();
        Check(shift.ExpectedCash == 608000 && shift.CountedCash == 600000, "phát hiện thiếu 8.000 đ trong két");

        // ----- Danh mục -----
        Check(await shop.SaveProductAsync(staff, product with { Price = 1 }) is not null, "nhân viên không sửa giá");
        Check(await shop.SaveTableAsync(admin, table with { PricePerHour = 70000 }) is null, "quản lý sửa giá bàn");
        Check(await shop.SaveProductAsync(admin, new Product(0, "Trà đá", "Ly", 5000, 10, true)) is null, "thêm món mới");

        // ----- Giao dịch và nhật ký -----
        var before = (await store.ListTablesAsync()).Count;
        try
        {
            await gate.RunAsync<int>(async () =>
            {
                await store.SaveTableAsync(new BilliardTable(0, "Bàn ma", "Pool", 1000, false));
                throw new InvalidOperationException("lỗi giữa chừng");
            });
        }
        catch (InvalidOperationException) { }
        Check((await store.ListTablesAsync()).Count == before, "lỗi giữa chừng thì không ghi gì");

        Check(await audit.FindTamperedAsync() is null, "chuỗi nhật ký nguyên vẹn");
        Check(await new AuditLog(store, clock, [1, 2, 3]).FindTamperedAsync() is not null, "sai khóa thì không xác minh được");
        if (store is MemoryStore memory)
        {
            memory.Tamper(3, "đã sửa");
            Check(await audit.FindTamperedAsync() == 3, "sửa một dòng nhật ký bị phát hiện");
        }

        // ----- Xác thực 2 lớp -----
        Check(Totp.Code("GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ", 1) == "287082", "TOTP khớp mẫu RFC 6238");
        await accounts.CreateAsync(admin, "haibuoc", "Hai Bước", Role.Manager, Temp);
        var id = (await store.FindByUsernameAsync("haibuoc"))!.Id;
        var secret = Totp.NewSecret();
        string Now() => Totp.Code(secret, Totp.Step(clock.Now));
        Check(await accounts.SetTwoFactorAsync(id, Temp, secret, "000000x") is not null, "mã sai thì không bật");
        var first = Now();
        Check(await accounts.SetTwoFactorAsync(id, Temp, secret, first) is null, "bật 2FA");
        Check((await store.FindByIdAsync(id))!.TotpSecret != secret, "khóa được mã hóa khi lưu");
        Check(await accounts.SignInAsync("haibuoc", Temp) is null, "thiếu mã thì không đăng nhập được");
        Check(await accounts.SignInAsync("haibuoc", Temp, first) is null, "mã đã dùng không dùng lại được");
        clock.Now = clock.Now.AddSeconds(60);
        Check(await accounts.SignInAsync("haibuoc", Temp, Now()) is not null, "mã mới thì đăng nhập được");
        for (var i = 0; i < Authenticator.MaxFailedAttempts; i++) await accounts.SignInAsync("haibuoc", Temp, "x");
        clock.Now = clock.Now.AddSeconds(60);
        Check(await accounts.SignInAsync("haibuoc", Temp, Now()) is null, "sai mã nhiều lần thì bị khóa");
    }
}

class TestClock : TimeProvider
{
    public DateTimeOffset Now = DateTimeOffset.UnixEpoch;
    public override DateTimeOffset GetUtcNow() => Now;
}
