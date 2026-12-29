using System.Net;
using System.Text.RegularExpressions;
using BilliardManager.Data;
using BilliardManager.Security;
using BilliardManager.Shop;
using BilliardManager.Web;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

const string Temp = "mat-khau-tam-001", New = "mat-khau-moi-002";
var failures = 0;
void Check(bool ok, string name)
{
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name}");
    if (!ok) failures++;
}

var webRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../src/BilliardManager"));

// ---------- Nghiệp vụ: chạy trên kho giả, và trên PostgreSQL thật nếu có TEST_DB ----------
await Scenarios.RunAsync(new MemoryStore(), Check, "bộ nhớ");
if (Environment.GetEnvironmentVariable("TEST_DB") is { Length: > 0 } testDb)
    await Scenarios.RunAsync(await TestDatabase.CreateAsync(testDb), Check, "PostgreSQL");
else
    Console.WriteLine("BỎ QUA  kiểm thử PostgreSQL (chưa đặt TEST_DB)");

// ---------- Ứng dụng web qua HTTP thật ----------
async Task<(Microsoft.AspNetCore.Builder.WebApplication app, Uri url)> Start()
{
    var app = AppBuilder.Create(
        ["--urls=http://127.0.0.1:0", $"--contentRoot={webRoot}", "--environment=Production", "--Logging:LogLevel:Default=Warning"],
        (services, _) => services.AddSingletonStore(new MemoryStore()));
    var accounts = app.Services.GetRequiredService<AccountService>();
    await accounts.EnsureFirstAdminAsync(Temp);
    await accounts.CreateAsync(null, "thungan", "Thu Ngân", Role.Staff, Temp);
    await app.StartAsync();
    var url = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
    return (app, new Uri(url));
}

{
    var (app, url) = await Start();
    var admin = new Browser(url);
    var staff = new Browser(url);

    var r = await admin.Get("/");
    Check(r.StatusCode == HttpStatusCode.Redirect && r.Headers.Location!.ToString().Contains("/Login"), "chưa đăng nhập bị chuyển về trang đăng nhập");
    r = await admin.Get("/Login");
    Check(r.Headers.Contains("Content-Security-Policy") && r.Headers.Contains("X-Frame-Options"), "có header bảo mật");
    r = await admin.Http.PostAsync("/Login", new FormUrlEncodedContent(new Dictionary<string, string> { ["username"] = "admin", ["password"] = Temp }));
    Check(r.StatusCode == HttpStatusCode.BadRequest, "thiếu token CSRF bị từ chối");
    r = await admin.Get("/site.css");
    Check(r.StatusCode == HttpStatusCode.OK, "tải được CSS");
    Check((await admin.Get("/robots.txt")).StatusCode == HttpStatusCode.OK
          && (await admin.Get("/favicon.svg")).StatusCode == HttpStatusCode.OK, "robots.txt và favicon không bị chuyển về đăng nhập");

    r = await admin.Post("/Login", "/Login", ("username", "admin"), ("password", Temp));
    var cookie = string.Join(";", r.Headers.TryGetValues("Set-Cookie", out var v) ? v : []);
    Check(cookie.Contains("httponly") && cookie.Contains("samesite=strict"), "cookie HttpOnly + SameSite=Strict");
    r = await admin.Get("/");
    Check(r.Headers.Location?.ToString().Contains("/ChangePassword") == true, "buộc đổi mật khẩu tạm");
    r = await admin.Get("/Users");
    Check(r.Headers.Location?.ToString().Contains("/ChangePassword") == true, "chưa đổi mật khẩu thì không vào được trang quản trị");
    r = await admin.Post("/ChangePassword", "/ChangePassword", ("current", Temp), ("next", New), ("confirm", New));
    Check(r.StatusCode == HttpStatusCode.Redirect, "đổi mật khẩu thành công");
    Check((await admin.Get("/")).StatusCode == HttpStatusCode.OK, "admin xem được danh sách bàn");
    var users = await (await admin.Get("/Users")).Content.ReadAsStringAsync();
    Check(users.Contains("thungan") && !users.Contains(Temp), "admin xem được tài khoản, không lộ mật khẩu");

    await staff.Post("/Login", "/Login", ("username", "thungan"), ("password", Temp));
    await staff.Post("/ChangePassword", "/ChangePassword", ("current", Temp), ("next", New), ("confirm", New));
    r = await staff.Get("/Users");
    Check(r.Headers.Location?.ToString().Contains("/Denied") == true, "nhân viên gõ thẳng URL quản trị bị chặn");
    r = await staff.Post("/", "/Users?handler=Role", ("id", "1"), ("role", "Staff"));
    Check(r.Headers.Location?.ToString().Contains("/Denied") == true, "nhân viên POST thẳng vào chức năng admin bị chặn");

    // Luồng bán hàng qua giao diện
    await staff.Post("/Shift", "/Shift?handler=Open", ("cash", "500000"));
    await staff.Post("/", "/", ("tableId", "1"));
    await staff.Post("/Session?id=1", "/Session?handler=Add", ("id", "1"), ("productId", "1"), ("quantity", "2"));
    await staff.Post("/Session?id=1", "/Session?handler=Pay", ("id", "1"), ("method", "Cash"), ("discount", "0"), ("reason", ""));
    var invoices = await (await staff.Get("/Invoices")).Content.ReadAsStringAsync();
    Check(invoices.Contains("Đề nghị hủy"), "bán hàng qua web: mở ca, mở bàn, gọi món, thu tiền");
    foreach (var page in new[] { "/", "/Shift", "/Invoices", "/Products", "/Tables", "/Reports", "/Audit" })
        Check((await admin.Get(page)).StatusCode == HttpStatusCode.OK, "admin mở được " + page);
    foreach (var page in new[] { "/Products", "/Tables", "/Reports", "/Audit" })
        Check((await staff.Get(page)).Headers.Location?.ToString().Contains("/Denied") == true, "nhân viên bị chặn ở " + page);

    r = await admin.Post("/Users", "/Users?handler=Active", ("id", "2"), ("active", "false"));
    Check(r.StatusCode == HttpStatusCode.Redirect, "admin khóa nhân viên");
    r = await staff.Get("/");
    Check(r.Headers.Location?.ToString().Contains("/Login") == true, "bị khóa là mất phiên ngay");

    var stolen = new Browser(url, admin.Cookies());
    await admin.Post("/", "/Logout");
    Check((await stolen.Get("/")).StatusCode == HttpStatusCode.Redirect, "cookie sao chép hết hiệu lực sau đăng xuất");
    await app.StopAsync();
}

{
    var (app, url) = await Start();
    var b = new Browser(url);
    var last = HttpStatusCode.OK;
    for (var i = 0; i < 11; i++)
        last = (await b.Post("/Login", "/Login", ("username", "khongco"), ("password", "x"))).StatusCode;
    Check(last == HttpStatusCode.TooManyRequests, "giới hạn số lần thử đăng nhập theo IP");
    await app.StopAsync();
}

Console.WriteLine(failures == 0 ? "\nTất cả đều đạt." : $"\n{failures} kiểm tra lỗi.");
return failures;

static class Registration
{
    public static void AddSingletonStore(this Microsoft.Extensions.DependencyInjection.IServiceCollection s, IStore store) =>
        Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton(s, store);
}

/// <summary>Trình duyệt tối giản: giữ cookie và tự lấy token CSRF trước khi gửi form.</summary>
class Browser
{
    private readonly CookieContainer _jar = new();
    private readonly Uri _url;
    public HttpClient Http { get; }

    public Browser(Uri url, string? cookies = null)
    {
        _url = url;
        if (cookies is not null)
            foreach (var c in cookies.Split("; ")) _jar.SetCookies(url, c);
        Http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = _jar }) { BaseAddress = url };
    }

    public string Cookies() => _jar.GetCookieHeader(_url);
    public Task<HttpResponseMessage> Get(string path) => Http.GetAsync(path);

    public async Task<HttpResponseMessage> Post(string formPage, string target, params (string, string)[] fields)
    {
        var html = await (await Get(formPage)).Content.ReadAsStringAsync();
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        var data = fields.ToDictionary(f => f.Item1, f => f.Item2);
        data["__RequestVerificationToken"] = token;
        return await Http.PostAsync(target, new FormUrlEncodedContent(data));
    }
}
