using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;

namespace Extension.Persistance.Concretes.Services.Website.GraphQl;

/// <summary>
/// AI Sohbet'in Shopify isteklerinin ortak yolu: değişkenleri JSON'a çevirir, Shopify'ın istek sınırına takılan (Throttled / 429)
/// isteği bekleyip yeniden gönderir. Sınıra takılan istek Shopify'da çalışmadan reddedildiği için değişiklik de yeniden gönderilir.
/// </summary>
internal static class ShopifyGraphQlRunner
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // Standart mağazada saniyede 100 puan geri dolar; 1000 puanlık sorgu için en çok ~10 sn beklemek yeter.
    private static readonly TimeSpan[] ThrottleDelays =
        [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(8), TimeSpan.FromSeconds(12), TimeSpan.FromSeconds(15)];

    public static async Task<JsonElement?> RunAsync(
        this IShopifyService service, Guid companyId, string query, object? variables, bool allowMutation, CancellationToken cancellationToken)
    {
        var request = new GraphQlQueryRequest(
            query, variables is null ? null : JsonSerializer.SerializeToElement(variables, Json), allowMutation);

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await service.ExecuteGraphQlAsync(companyId, request, cancellationToken);
            }
            catch (AppException ex) when (attempt < ThrottleDelays.Length && IsThrottled(ex.Message))
            {
                await Task.Delay(ThrottleDelays[attempt], cancellationToken);
            }
        }
    }

    /// <summary>Boş cevap hatadır: kayıt yok sanılmasın.</summary>
    public static async Task<T> RunAsync<T>(
        this IShopifyService service, Guid companyId, string query, object? variables, bool allowMutation, CancellationToken cancellationToken)
        where T : class
        => (await service.RunAsync(companyId, query, variables, allowMutation, cancellationToken))?.Deserialize<T>(Json)
            ?? throw new InvalidOperationException("Shopify boş cevap döndü.");

    private static bool IsThrottled(string message)
        => message.Contains("Throttled", StringComparison.OrdinalIgnoreCase)
            || message.Contains(" 429 ", StringComparison.Ordinal);
}
