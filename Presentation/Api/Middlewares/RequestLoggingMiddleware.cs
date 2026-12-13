using System.Diagnostics;
using Api.Common;

namespace Api.Middlewares;

/// <summary>
/// HTTP isteklerini ve yanıtlarını loglayan middleware.
/// </summary>
public class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;

    public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var stopwatch = Stopwatch.StartNew();
        var request = context.Request;

        _logger.LogInformation(
            "HTTP {Method} {Path}{QueryString} started | IP: {RemoteIp} | ContentType: {ContentType} | ContentLength: {ContentLength}",
            request.Method,
            request.Path,
            LogQueryString.Get(request),
            context.Connection.RemoteIpAddress,
            request.ContentType ?? "-",
            request.ContentLength ?? 0);

        try
        {
            await _next(context);
        }
        finally
        {
            stopwatch.Stop();
            var response = context.Response;

            _logger.LogInformation(
                "HTTP {Method} {Path} completed | StatusCode: {StatusCode} | Duration: {Duration}ms",
                request.Method,
                request.Path,
                response.StatusCode,
                stopwatch.ElapsedMilliseconds);
        }
    }
}

/// <summary>
/// RequestLoggingMiddleware için extension metodu.
/// </summary>
public static class RequestLoggingMiddlewareExtensions
{
    public static IApplicationBuilder UseRequestLogging(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<RequestLoggingMiddleware>();
    }
}
