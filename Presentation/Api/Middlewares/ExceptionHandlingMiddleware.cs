using System.Net;
using System.Text.Json;
using Api.Common;
using Api.Common.Models;
using Application.Services;
using Domain.Exceptions;

namespace Api.Middlewares;

/// <summary>
/// Uygulamadaki tüm unhandled exception'ları yakalar, AppLogs tablosuna yazar ve client'a standart hata yanıtı döner.
/// </summary>
public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception occurred: {Message}", ex.Message);

            await LogToDatabase(context, ex);
            await WriteErrorResponse(context, ex);
        }
    }

    private static async Task LogToDatabase(HttpContext context, Exception ex)
    {
        try
        {
            var logService = context.RequestServices.GetService<ILogService>();
            if (logService is null)
                return;

            var request = context.Request;
            var userIp = context.Connection.RemoteIpAddress?.ToString() ?? "-";

            var queryString = LogQueryString.Get(request);
            var statusCode = ResolveStatusCode(ex);

            // Beklenen iş hatası (kayıt bulunamadı, yetki yok vb.): teknik döküm yazılmaz, mesaj ve kod yeter
            if (ex is AppException && statusCode < (int)HttpStatusCode.InternalServerError)
            {
                await logService.LogWarningAsync(
                    message: ex.Message,
                    source: ex.Source ?? ex.GetType().Name,
                    requestPath: request.Path,
                    requestMethod: request.Method,
                    queryString: queryString,
                    userIp: userIp,
                    statusCode: statusCode);
                return;
            }

            await logService.LogErrorAsync(
                message: ex.Message,
                stackTrace: ex.StackTrace ?? string.Empty,
                source: ex.Source ?? ex.GetType().Name,
                requestPath: request.Path,
                requestMethod: request.Method,
                queryString: queryString,
                statusCode: statusCode,
                userIp: userIp);
        }
        catch (Exception logEx)
        {
            Console.Error.WriteLine($"[ExceptionMiddleware] Failed to log exception to database: {logEx.Message}");
            Console.Error.WriteLine($"[ExceptionMiddleware] Inner: {logEx.InnerException?.Message}");
        }
    }

    private static int ResolveStatusCode(Exception ex) => ex switch
    {
        AppException appEx => appEx.StatusCode,
        InvalidOperationException => (int)HttpStatusCode.BadRequest,
        KeyNotFoundException => (int)HttpStatusCode.NotFound,
        UnauthorizedAccessException => (int)HttpStatusCode.Unauthorized,
        _ => (int)HttpStatusCode.InternalServerError
    };

    private static async Task WriteErrorResponse(HttpContext context, Exception ex)
    {
        context.Response.StatusCode = ResolveStatusCode(ex);
        context.Response.ContentType = "application/json";

        string message;
        string? errorCode = null;

        if (ex is AppException appEx)
        {
            message = appEx.Message;
            errorCode = appEx.ErrorCode;
        }
        else
        {
            message = ex switch
            {
                InvalidOperationException => ex.Message,
                KeyNotFoundException => ex.Message,
                UnauthorizedAccessException => "Unauthorized access.",
                _ => "An unexpected error occurred."
            };
        }

        var innerError = BuildInnerErrorChain(ex);

        var response = ApiResponse<object>.Fail(message, context.Response.StatusCode, context.TraceIdentifier, errorCode, innerError);

        if (ex is AppException { RetryAfterSeconds: { } retryAfter })
        {
            response.RetryAfterSeconds = retryAfter;
            context.Response.Headers.RetryAfter = retryAfter.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        var json = JsonSerializer.Serialize(response, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        await context.Response.WriteAsync(json);
    }

    /// <summary>
    /// Exception zincirindeki tüm inner exception mesajlarını birleştirir.
    /// </summary>
    private static string? BuildInnerErrorChain(Exception ex)
    {
        if (ex.InnerException is null)
            return null;

        var messages = new List<string>();
        var inner = ex.InnerException;
        while (inner is not null)
        {
            messages.Add(inner.Message);
            inner = inner.InnerException;
        }

        return string.Join(" -> ", messages);
    }
}

/// <summary>
/// ExceptionHandlingMiddleware için extension metodu.
/// </summary>
public static class ExceptionHandlingMiddlewareExtensions
{
    public static IApplicationBuilder UseExceptionHandling(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<ExceptionHandlingMiddleware>();
    }
}
