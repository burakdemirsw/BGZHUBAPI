using System.Net;
using System.Text.Json;
using Api.Common;
using Api.Common.Models;
using Application.Services;
using Domain.Exceptions;

namespace Api.Middlewares;

/// <summary>
/// Engellenen IP'den (dbo.BlockedIps) gelen her isteği 403 ile keser.
/// </summary>
// Yayın uçlarına izinsiz istek atan IP'ler DeployAllowedIpAttribute'ta engellenir. Engellenen IP'nin istekleri AppLogs'a
// yazılmasın diye RequestAudit'ten önce çalışır.
public class BlockedIpMiddleware
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly RequestDelegate _next;

    public BlockedIpMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, IBlockedIpService blockedIpService)
    {
        IPAddress? ip = ClientIp.Get(context);
        if (ip is not null && await blockedIpService.IsBlockedAsync(ip.ToString()))
        {
            AppException error = AppErrors.IpBlocked;
            context.Response.StatusCode = error.StatusCode;
            context.Response.ContentType = "application/json";
            var response = ApiResponse<object>.Fail(error.Message, error.StatusCode, context.TraceIdentifier, error.ErrorCode);
            await context.Response.WriteAsync(JsonSerializer.Serialize(response, JsonOptions));
            return;
        }

        await _next(context);
    }
}

/// <summary>
/// BlockedIpMiddleware için extension metodu.
/// </summary>
public static class BlockedIpMiddlewareExtensions
{
    public static IApplicationBuilder UseBlockedIpFilter(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<BlockedIpMiddleware>();
    }
}
