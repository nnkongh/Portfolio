using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Portfolio_Phong.Infrastructure
{
    /// <summary>
    /// Bảo vệ API quản trị bằng header "X-Admin-Key" so với cấu hình "Admin:ApiKey".
    /// Nếu chưa cấu hình key thì chặn toàn bộ (an toàn mặc định).
    /// Có thể thay bằng Microsoft Entra ID / JWT sau này.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public sealed class AdminApiKeyAttribute : Attribute, IAuthorizationFilter
    {
        public const string HeaderName = "X-Admin-Key";
        public const string ConfigKey = "Admin:ApiKey";

        public void OnAuthorization(AuthorizationFilterContext context)
        {
            var configuredKey = context.HttpContext.RequestServices
                .GetRequiredService<IConfiguration>()[ConfigKey];

            if (string.IsNullOrWhiteSpace(configuredKey))
            {
                context.Result = new ObjectResult(new ProblemDetails
                {
                    Status = StatusCodes.Status503ServiceUnavailable,
                    Title = $"API quản trị chưa được cấu hình ({ConfigKey}).",
                })
                { StatusCode = StatusCodes.Status503ServiceUnavailable };
                return;
            }

            // Trang /admin: đã nhập đúng code → cookie phiên. Bắt buộc kèm header X-Admin-Request
            // (trang khác không tự gửi được header này) để chặn CSRF.
            var http = context.HttpContext;
            if (http.Request.Headers.ContainsKey(AdminGate.RequestHeader) && AdminGate.IsSignedIn(http))
                return;

            if (!http.Request.Headers.TryGetValue(HeaderName, out var providedKey)
                || !AdminGate.SecureEquals(configuredKey, providedKey.ToString()))
            {
                context.Result = new UnauthorizedResult();
            }
        }
    }
}
