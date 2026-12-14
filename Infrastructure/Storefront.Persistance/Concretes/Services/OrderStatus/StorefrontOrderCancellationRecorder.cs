using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Domain.Entities;
using Storefront.Persistance.Context.Configurations;

namespace Storefront.Persistance.Concretes.Services.OrderStatus;

/// <summary>Sohbetten yapılan iptali Siparişler → İptaller listesi için kaydeder.</summary>
public class StorefrontOrderCancellationRecorder(
    IServiceScopeFactory scopeFactory,
    ILogger<StorefrontOrderCancellationRecorder> logger)
{
    /// <summary>
    /// Ayrı bağlamda yazılır: çağıranın henüz kaydetmediği değişiklikler bu kayıtla birlikte veritabanına gitmez. Sipariş sitede
    /// iptal edilmiştir; kaydın yazılamaması ziyaretçiye hata olarak dönmez.
    /// </summary>
    public async Task RecordAsync(StorefrontChatSession session, StorefrontOrderCancelRequest request, StorefrontGatewayCancelResult result)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<IStorefrontRepository<StorefrontOrderCancellation>>();
            var now = DateTime.UtcNow;
            await repository.AddAsync(new StorefrontOrderCancellation
            {
                Id = Guid.NewGuid(),
                CompanyId = session.CompanyId,
                SessionId = session.Id,
                OrderNumber = request.OrderNumber,
                IsRequest = result.Stage == StorefrontOrderCancelStage.CancelRequested,
                Phone = request.VerifiedPhone,
                CustomerName = Truncate(request.CustomerName, StorefrontOrderCancellationConfiguration.MaxNameLength),
                PaymentMethodName = Truncate(request.PaymentName, StorefrontOrderCancellationConfiguration.MaxNameLength),
                OrderDate = request.OrderDate,
                OrderTotal = request.OrderTotal,
                ItemCount = request.ItemCount,
                ProductSummary = Truncate(request.ProductSummary, StorefrontOrderCancellationConfiguration.MaxProductSummaryLength),
                IsPaid = result.IsPaid,
                IsExported = result.IsExported,
                CreatedDate = now,
                UpdatedDate = now,
            });
            await repository.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Sohbetten yapılan iptal kaydedilemedi. Order={OrderNumber}, Session={SessionId}", request.OrderNumber, session.Id);
        }
    }

    private static string? Truncate(string? value, int maxLength) => value?.Trim() switch
    {
        null or "" => null,
        { } text when text.Length > maxLength => text[..(maxLength - 1)] + "…",
        { } text => text,
    };
}
