using System.Diagnostics;
using Application.Services;

namespace Api.Middlewares;

/// <summary>
/// Tüm HTTP isteklerini AppLogs tablosuna kaydeder.
/// </summary>
public class RequestAuditMiddleware
{
    private readonly RequestDelegate _next;

    public RequestAuditMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var stopwatch = Stopwatch.StartNew();

        try
        {
            await _next(context);
        }
        finally
        {
            stopwatch.Stop();
            await LogRequestToDatabase(context, stopwatch.ElapsedMilliseconds);
        }
    }

    private static async Task LogRequestToDatabase(HttpContext context, long durationMs)
    {
        try
        {
            var logService = context.RequestServices.GetService<ILogService>();
            if (logService is null)
            {
                Console.WriteLine("[RequestAudit] ILogService is NULL - not registered in DI!");
                return;
            }

            var request = context.Request;
            var userIp = context.Connection.RemoteIpAddress?.ToString() ?? "-";

            await logService.LogRequestAsync(
                requestPath: request.Path,
                requestMethod: request.Method,
                queryString: request.QueryString.ToString(),
                statusCode: context.Response.StatusCode,
                durationMs: durationMs,
                userIp: userIp);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[RequestAudit] Failed to log request to database: {ex.Message}");
            Console.Error.WriteLine($"[RequestAudit] Inner: {ex.InnerException?.Message}");
        }
    }
}

/// <summary>
/// RequestAuditMiddleware için extension metodu.
/// </summary>
public static class RequestAuditMiddlewareExtensions
{
    public static IApplicationBuilder UseRequestAudit(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<RequestAuditMiddleware>();
    }
}
