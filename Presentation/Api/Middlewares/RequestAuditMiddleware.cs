using System.Diagnostics;
using Api.Common;
using Application.DTOs.Logging;
using Application.Services;
using Microsoft.Extensions.Options;

namespace Api.Middlewares;

/// <summary>
/// Hatalı (400 ve üzeri) ve yavaş (<see cref="RequestAuditOptions.SlowRequestMs"/>) HTTP isteklerini AppLogs tablosuna
/// kaydeder; diğer başarılı istekler yazılmaz.
/// </summary>
// Hata fırlatan istek burada yazılmaz: onu durum kodunu belirleyen ExceptionHandlingMiddleware yazar.
public class RequestAuditMiddleware
{
    private readonly RequestDelegate _next;
    private readonly int _slowRequestMs;

    public RequestAuditMiddleware(RequestDelegate next, IOptions<RequestAuditOptions> options)
    {
        _next = next;
        _slowRequestMs = options.Value.SlowRequestMs;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var stopwatch = Stopwatch.StartNew();

        await _next(context);

        stopwatch.Stop();
        if (ShouldLog(context, stopwatch.ElapsedMilliseconds))
            await LogRequestToDatabase(context, stopwatch.ElapsedMilliseconds);
    }

    private bool ShouldLog(HttpContext context, long durationMs)
    {
        if (context.Response.StatusCode >= StatusCodes.Status400BadRequest)
            return true;

        // Canlı bağlantılar (SignalR) kullanıcı sayfada kaldıkça açıktır; süreleri yavaşlık göstermez
        return _slowRequestMs > 0
            && durationMs >= _slowRequestMs
            && !context.Request.Path.StartsWithSegments("/hubs");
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
                queryString: LogQueryString.Get(request),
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
