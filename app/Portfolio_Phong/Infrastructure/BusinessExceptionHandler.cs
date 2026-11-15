using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Portfolio_Phong.Infrastructure
{
    /// <summary>
    /// Chuyển exception nghiệp vụ (ném từ code của project) thành HTTP response:
    ///  KeyNotFoundException → 404, ArgumentException → 400, InvalidOperationException → 409.
    /// Exception từ thư viện (EF, AWS S3 SDK...) không xử lý ở đây → 500, không lộ chi tiết.
    /// </summary>
    public sealed class BusinessExceptionHandler : IExceptionHandler
    {
        private const string AppNamespace = "Portfolio_Phong";

        public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken ct)
        {
            var status = exception switch
            {
                KeyNotFoundException => StatusCodes.Status404NotFound,
                ArgumentException => StatusCodes.Status400BadRequest,
                InvalidOperationException => StatusCodes.Status409Conflict,
                _ => 0,
            };

            if (status == 0 || !IsThrownByApp(exception)) return false;

            httpContext.Response.StatusCode = status;
            await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = status,
                Title = GetMessage(exception),
                Instance = httpContext.Request.Path,
            }, ct);
            return true;
        }

        private static bool IsThrownByApp(Exception ex)
            => ex.TargetSite?.DeclaringType?.Namespace?.StartsWith(AppNamespace, StringComparison.Ordinal) == true;

        private static string GetMessage(Exception ex)
            => ex is ArgumentException { ParamName: not null } ae
                ? ae.Message.Replace($" (Parameter '{ae.ParamName}')", string.Empty)
                : ex.Message;
    }
}
