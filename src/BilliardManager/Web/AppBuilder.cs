using System.Security.Claims;
using System.Threading.RateLimiting;
using BilliardManager.Data;
using BilliardManager.Security;
using BilliardManager.Shop;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

namespace BilliardManager.Web;

public static class AppBuilder
{
    public const string MustChangeClaim = "must_change";
    public const string StampClaim = "stamp";

    public static WebApplication Create(string[] args, Action<IServiceCollection, IConfiguration> addStore)
    {
        var builder = WebApplication.CreateBuilder(args);
        var services = builder.Services;

        addStore(services, builder.Configuration);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher<Account>, PasswordHasher<Account>>();
        services.AddSingleton<Authenticator>();
        services.AddSingleton<WriteGate>();
        services.AddSingleton(sp => new AuditLog(sp.GetRequiredService<IStore>(),
            sp.GetRequiredService<TimeProvider>(), AuditLog.LoadKey(builder.Configuration["KEYS_DIR"])));
        services.AddSingleton<AccountService>();
        services.AddSingleton<ShopService>();

        services.AddRazorPages(o => o.Conventions
                .AuthorizeFolder("/Users", nameof(Permission.ManageUsers))
                .AuthorizePage("/Products", nameof(Permission.ManageCatalog))
                .AuthorizePage("/Tables", nameof(Permission.ManageCatalog))
                .AuthorizePage("/Reports", nameof(Permission.ViewReports))
                .AuthorizePage("/Audit", nameof(Permission.ViewReports)))
            .AddApplicationPart(typeof(AppBuilder).Assembly);

        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(o =>
            {
                o.LoginPath = "/Login";
                o.AccessDeniedPath = "/Denied";
                o.Cookie.Name = "bida.auth";
                o.Cookie.HttpOnly = true;
                o.Cookie.SameSite = SameSiteMode.Strict;
                // Chạy cục bộ bằng HTTP; khi đưa lên máy chủ thật phải dùng HTTPS.
                o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                o.ExpireTimeSpan = TimeSpan.FromHours(8);
                o.SlidingExpiration = false;
                o.Events.OnValidatePrincipal = ValidateAsync;
            });

        // Cookie chống CSRF cũng phải có cờ Secure khi chạy HTTPS.
        services.AddAntiforgery(o => o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest);

        services.AddAuthorization(o =>
        {
            o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
            foreach (var permission in Enum.GetValues<Permission>())
                o.AddPolicy(permission.ToString(), p => p.RequireAssertion(c =>
                    Enum.TryParse<Role>(c.User.FindFirstValue(ClaimTypes.Role), out var role)
                    && Permissions.Allows(role, permission)));
        });

        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
                HttpMethods.IsPost(ctx.Request.Method) && ctx.Request.Path.StartsWithSegments("/Login")
                    ? RateLimitPartition.GetFixedWindowLimiter(
                        ctx.Connection.RemoteIpAddress?.ToString() ?? "?",
                        _ => new() { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) })
                    : RateLimitPartition.GetNoLimiter(""));
        });

        if (builder.Configuration["KEYS_DIR"] is { Length: > 0 } keys)
            services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keys));

        var app = builder.Build();

        if (!app.Environment.IsDevelopment()) app.UseExceptionHandler("/Error");
        app.Use((ctx, next) =>
        {
            var h = ctx.Response.Headers;
            h.ContentSecurityPolicy = "default-src 'self'; frame-ancestors 'none'; form-action 'self'; base-uri 'none'";
            h.XContentTypeOptions = "nosniff";
            h.XFrameOptions = "DENY";
            h["Cross-Origin-Embedder-Policy"] = "require-corp";
            h["Cross-Origin-Opener-Policy"] = "same-origin";
            h["Cross-Origin-Resource-Policy"] = "same-origin";
            h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            h["Referrer-Policy"] = "no-referrer";
            h.CacheControl = "no-cache, no-store";
            h.Pragma = "no-cache";
            return next(ctx);
        });
        app.UseStaticFiles();
        app.UseRouting();
        app.UseRateLimiter();
        app.UseAuthentication();
        // Chưa đổi mật khẩu tạm thì không làm được gì khác ngoài đổi mật khẩu hoặc đăng xuất.
        app.Use((ctx, next) =>
        {
            var path = ctx.Request.Path;
            if (ctx.User.HasClaim(MustChangeClaim, "1")
                && !path.Equals("/ChangePassword", StringComparison.OrdinalIgnoreCase)
                && !path.Equals("/Logout", StringComparison.OrdinalIgnoreCase))
            {
                ctx.Response.Redirect("/ChangePassword");
                return Task.CompletedTask;
            }
            return next(ctx);
        });
        app.UseAuthorization();
        app.MapRazorPages();
        return app;
    }

    public static Task SignInAsync(HttpContext http, Account a)
    {
        var identity = new ClaimsIdentity(
        [
            new(ClaimTypes.NameIdentifier, a.Id.ToString()),
            new(ClaimTypes.Name, a.FullName),
            new(ClaimTypes.Role, a.Role.ToString()),
            new(StampClaim, a.SecurityStamp),
            new(MustChangeClaim, a.MustChangePassword ? "1" : "0")
        ], CookieAuthenticationDefaults.AuthenticationScheme);
        return http.SignInAsync(new ClaimsPrincipal(identity));
    }

    public static int UserId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>Mỗi request đối chiếu lại database: bị khóa hay đổi quyền là mất phiên ngay.</summary>
    private static async Task ValidateAsync(CookieValidatePrincipalContext ctx)
    {
        var store = ctx.HttpContext.RequestServices.GetRequiredService<IStore>();
        var account = await store.FindByIdAsync(ctx.Principal!.UserId());
        if (account is not { IsActive: true } || account.SecurityStamp != ctx.Principal!.FindFirstValue(StampClaim))
        {
            ctx.RejectPrincipal();
            await ctx.HttpContext.SignOutAsync();
        }
    }
}
