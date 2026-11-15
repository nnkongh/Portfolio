using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;

namespace Portfolio_Phong.Infrastructure
{
    /// <summary>
    /// Khoá trang quản trị /admin ở phía máy chủ:
    ///  - Chưa nhập đúng code (Admin:ApiKey) → mọi đường dẫn /admin/* chỉ trả về trang nhập code,
    ///    file trang admin không bao giờ được gửi về trình duyệt.
    ///  - Nhập đúng → cấp cookie phiên (HttpOnly, SameSite=Strict, mã hoá bằng Data Protection, hết hạn sau 8 giờ).
    ///  - API /api/admin/* chấp nhận cookie phiên này (kèm header X-Admin-Request) hoặc header X-Admin-Key như cũ.
    /// </summary>
    public static class AdminGate
    {
        public const string CookieName = "pf_admin";
        public const string RequestHeader = "X-Admin-Request";
        private const string Purpose = "Portfolio.AdminGate.v1";
        private static readonly TimeSpan Lifetime = TimeSpan.FromHours(8);
        private static readonly PathString AdminPath = new("/admin");

        // ------------------------------------------------------------------
        //  Phiên đăng nhập
        // ------------------------------------------------------------------

        public static bool IsSignedIn(HttpContext ctx)
        {
            if (!ctx.Request.Cookies.TryGetValue(CookieName, out var token) || string.IsNullOrEmpty(token))
                return false;
            try
            {
                var payload = Protector(ctx).Unprotect(token);           // "admin|<hết hạn unix>"
                var parts = payload.Split('|');
                return parts.Length == 2 && parts[0] == "admin"
                       && long.TryParse(parts[1], out var exp)
                       && DateTimeOffset.UtcNow.ToUnixTimeSeconds() < exp;
            }
            catch (CryptographicException)
            {
                return false;   // cookie giả / hỏng / khoá đã đổi
            }
        }

        public static bool CheckCode(HttpContext ctx, string? code)
        {
            var configured = ConfiguredKey(ctx);
            return !string.IsNullOrWhiteSpace(configured) && !string.IsNullOrEmpty(code)
                   && SecureEquals(configured, code.Trim());
        }

        public static string? ConfiguredKey(HttpContext ctx)
            => ctx.RequestServices.GetRequiredService<IConfiguration>()[AdminApiKeyAttribute.ConfigKey];

        public static bool SecureEquals(string expected, string actual)
            => CryptographicOperations.FixedTimeEquals(
                SHA256.HashData(Encoding.UTF8.GetBytes(expected)),
                SHA256.HashData(Encoding.UTF8.GetBytes(actual)));

        private static IDataProtector Protector(HttpContext ctx)
            => ctx.RequestServices.GetRequiredService<IDataProtectionProvider>().CreateProtector(Purpose);

        private static void SignIn(HttpContext ctx)
        {
            var exp = DateTimeOffset.UtcNow.Add(Lifetime);
            var token = Protector(ctx).Protect("admin|" + exp.ToUnixTimeSeconds());
            ctx.Response.Cookies.Append(CookieName, token, new CookieOptions
            {
                HttpOnly = true,
                Secure = ctx.Request.IsHttps,
                SameSite = SameSiteMode.Strict,
                Path = "/",
                Expires = exp,
            });
        }

        private static void SignOut(HttpContext ctx)
            => ctx.Response.Cookies.Delete(CookieName, new CookieOptions { Path = "/", SameSite = SameSiteMode.Strict });

        // ------------------------------------------------------------------
        //  Middleware
        // ------------------------------------------------------------------

        /// <summary>Đặt TRƯỚC UseDefaultFiles / UseStaticFiles.</summary>
        public static IApplicationBuilder UseAdminGate(this IApplicationBuilder app) => app.Use(async (ctx, next) =>
        {
            var path = ctx.Request.Path;
            if (!path.StartsWithSegments(AdminPath, StringComparison.OrdinalIgnoreCase, out var rest))
            {
                await next();
                return;
            }

            ctx.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
            ctx.Response.Headers["Cache-Control"] = "no-store";

            // POST /admin/login
            if (rest.Equals("/login", StringComparison.OrdinalIgnoreCase) && HttpMethods.IsPost(ctx.Request.Method))
            {
                var form = ctx.Request.HasFormContentType ? await ctx.Request.ReadFormAsync() : null;
                if (CheckCode(ctx, form?["code"]))
                {
                    SignIn(ctx);
                    ctx.Response.Redirect("/admin/");
                    return;
                }
                await Task.Delay(1000);   // làm chậm đoán mò
                var message = string.IsNullOrWhiteSpace(ConfiguredKey(ctx))
                    ? "Máy chủ chưa cấu hình code quản trị (Admin:ApiKey)."
                    : "Code không đúng.";
                await WriteLoginPage(ctx, StatusCodes.Status401Unauthorized, message);
                return;
            }

            // POST /admin/logout
            if (rest.Equals("/logout", StringComparison.OrdinalIgnoreCase) && HttpMethods.IsPost(ctx.Request.Method))
            {
                SignOut(ctx);
                ctx.Response.Redirect("/admin");
                return;
            }

            if (!IsSignedIn(ctx))
            {
                // Chưa đăng nhập: chỉ trả trang nhập code, không lộ bất kỳ file nào trong /admin
                await WriteLoginPage(ctx, StatusCodes.Status200OK, null);
                return;
            }

            // Đã đăng nhập: /admin → /admin/ để file tĩnh index.html được phục vụ đúng
            if (!rest.HasValue)
            {
                ctx.Response.Redirect("/admin/");
                return;
            }
            await next();
        });

        private static Task WriteLoginPage(HttpContext ctx, int status, string? error)
        {
            ctx.Response.StatusCode = status;
            ctx.Response.ContentType = "text/html; charset=utf-8";
            var err = error is null ? "" : $"<p style=\"color:#b00020\">{WebUtility.HtmlEncode(error)}</p>";
            return ctx.Response.WriteAsync($$"""
                <!DOCTYPE html>
                <html lang="vi">
                <head>
                <meta charset="utf-8">
                <meta name="viewport" content="width=device-width, initial-scale=1">
                <meta name="robots" content="noindex, nofollow">
                <title>Quản trị</title>
                </head>
                <body style="font-family:system-ui,sans-serif;max-width:360px;margin:15vh auto;padding:0 16px">
                <h1 style="font-size:20px">Quản trị</h1>
                {{err}}
                <form method="post" action="/admin/login">
                  <label for="code">Nhập code</label><br>
                  <input id="code" name="code" type="password" autocomplete="current-password" required autofocus
                         style="width:100%;padding:8px;margin:6px 0 12px;font-size:16px">
                  <button type="submit" style="padding:8px 16px;font-size:16px">Vào</button>
                </form>
                </body>
                </html>
                """);
        }
    }
}
