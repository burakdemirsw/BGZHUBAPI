using System;
using System.Text.Json;
using System.Threading.Tasks;
using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Storefront.Persistance.Concretes.Services.Order;

/// <summary>
/// Siteye yazan çağrıların ExtensionRequestLogs kaydı. Kayda kişisel veri (ad, telefon, adres) konmaz: çağıran yalnız
/// kimlikleri ve tutarları verir.
/// </summary>
public sealed class StorefrontGatewayRequestLog(
    IExtensionRequestLogRepository requestLogRepository,
    ILogger<StorefrontGatewayRequestLog> logger)
{
    private const int MaxResponseLength = 4000;
    private const int MaxErrorLength = 1000;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Çağrıyı süresiyle kaydeder; kaydın yazılamaması asıl işlemi bozmaz.</summary>
    public async Task WriteAsync(
        Guid companyId, string providerCode, string toolName, object request, object? response, string? error, bool succeeded, long durationMs)
    {
        try
        {
            var now = DateTime.UtcNow;
            await requestLogRepository.AddAsync(new ExtensionRequestLog
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                ProviderCode = providerCode,
                ToolName = toolName,
                RequestJson = JsonSerializer.Serialize(request, Json),
                ResponseJson = Truncate(response is null ? null : JsonSerializer.Serialize(response, Json), MaxResponseLength),
                IsSuccess = succeeded,
                ErrorMessage = Truncate(error, MaxErrorLength),
                RowCount = succeeded ? 1 : 0,
                DurationMs = durationMs,
                CreatedDate = now.AddMilliseconds(-durationMs),
                UpdatedDate = now,
            });
            await requestLogRepository.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Storefront site çağrısının logu yazılamadı. Provider={Provider}, Tool={Tool}", providerCode, toolName);
        }
    }

    private static string? Truncate(string? value, int maxLength)
        => value is null || value.Length <= maxLength ? value : value[..maxLength];
}
