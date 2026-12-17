using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.Order;

/// <summary>
/// Shopify'da sohbet siteye sipariş yazmaz: müşteri ürünleri sohbette sepetine ekler, ödeme adımında widget ürünleri sitenin
/// kendi sepetine taşır (widget.js → SITE_CARTS, Shopify'ın /cart/add.js'i) ve sitenin ödeme sayfasını açar. Ödeme yöntemlerini
/// (kart, kapıda ödeme, havale…), kargoyu ve kuponu Shopify'ın ödeme sayfası sunar. Bu yüzden yalnız sitenin ödeme sayfası
/// (<see cref="StorefrontCodes.PaymentMethods.CardOnline"/>) vardır; havale ve kapıda ödeme sohbette sunulmaz
/// (<see cref="GetDefaultPaymentType"/> null). Üye siteden okunmaz: ad, adres ve telefon Shopify'ın ödeme sayfasında girilir.
/// Verilmiş sipariş sohbetten iptal edilebilir; "iptal talebi" durumu Shopify'da yoktur.
/// </summary>
public class ShopifyStorefrontOrderGateway(
    IShopifyOrderService orderService,
    ILogger<ShopifyStorefrontOrderGateway> logger) : IStorefrontOrderGateway, IStorefrontOrderCancelGateway
{
    private const string SiteName = "Shopify";
    /// <summary>Shopify'daki siparişin geçmişine yazılan not.</summary>
    private const string CancelNote = "Müşteri, site asistanıyla sohbetinden iptal etti.";
    /// <summary>Shopify iptali sırayla yapar: bitene kadar sipariş en fazla bu kadar kez, bu aralıkla yeniden okunur.</summary>
    private const int CancelCheckCount = 5;
    private static readonly TimeSpan CancelCheckDelay = TimeSpan.FromSeconds(2);

    /// <summary>Mağazanın iptaline izin verebildiği durumlar (<see cref="ShopifyOrderStatusKeys"/>).</summary>
    private static readonly IReadOnlyList<StorefrontCancelStatus> SelectableCancelStatuses =
    [
        new(ShopifyOrderStatusKeys.WaitingPayment, "Ödemesi alınmamış, hazırlanmamış (havale, kapıda ödeme)", IsRecommended: true),
        new(ShopifyOrderStatusKeys.Unfulfilled, "Ödendi, hazırlanmamış", IsRecommended: true),
        new(ShopifyOrderStatusKeys.OnHold, "Beklemede", IsRecommended: false),
        new(ShopifyOrderStatusKeys.Scheduled, "İleri tarihte gönderilecek", IsRecommended: false),
        new(ShopifyOrderStatusKeys.InProgress, "Hazırlanıyor", IsRecommended: false,
            "Shopify hazırlanan siparişin iptalini kabul etmezse müşteri mağazanıza yönlendirilir."),
    ];

    private static readonly Dictionary<string, StorefrontOrderCancelStage> ClosedCancelStages = new(StringComparer.Ordinal)
    {
        [ShopifyOrderStatusKeys.Cancelled] = StorefrontOrderCancelStage.Cancelled,
    };

    /// <inheritdoc />
    public string ProviderCode => StorefrontCodes.SourceProviders.Shopify;

    /// <summary>Siteye sipariş yazılmadığı için kullanılmaz; siparişin kaynağı Shopify'da Online Store'dur.</summary>
    public string DefaultOrderSource => "Online Store";

    /// <summary>Sepetin siteye taşındığı, mağazanın kendi sitesinde bir kez denenmeli; kapalı başlar.</summary>
    public bool IsEnabledByDefault => false;

    /// <inheritdoc />
    public bool UsesPlatformCodes => false;

    /// <inheritdoc />
    public bool CanReadMemberOrders => false;

    /// <inheritdoc />
    public bool SupportsSiteCheckout => true;

    /// <inheritdoc />
    public bool AcceptsNewOrderSource => false;

    /// <summary>Siteye sipariş yazılmaz; sitenin ödeme sayfası her zaman kullanılabilir, denetlenecek bir şey yoktur.</summary>
    public Task EnsureReadyAsync(Guid companyId, IReadOnlyCollection<StorefrontGatewayPaymentMethod> paymentMethods, CancellationToken cancellationToken = default)
        => paymentMethods.Count == 0 ? Task.CompletedTask : throw StorefrontErrors.OrderWriteNotSupported(SiteName);

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> GetOrderSourcesAsync(Guid companyId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<string>>([]);

    /// <summary>Havale ve kapıda ödeme sohbette sunulmaz; Shopify'ın ödeme sayfası sunar.</summary>
    public int? GetDefaultPaymentType(string paymentMethodCode) => null;

    /// <inheritdoc />
    public Task<string?> EnsureCustomerAsync(Guid companyId, StorefrontGatewayCustomer customer, string? knownExternalId, CancellationToken cancellationToken = default)
        => Task.FromResult(knownExternalId);

    /// <summary>Üye siteden aranmaz; müşteri bilgilerini Shopify'ın ödeme sayfasında girer.</summary>
    public Task<StorefrontGatewayMember?> FindMemberByPhoneAsync(Guid companyId, string mobilePhone, CancellationToken cancellationToken = default, TimeSpan? timeout = null)
        => Task.FromResult<StorefrontGatewayMember?>(null);

    /// <inheritdoc />
    public Task<bool> IsMemberPhoneAsync(Guid companyId, string externalCustomerId, string mobilePhone, CancellationToken cancellationToken = default)
        => Task.FromResult(false);

    /// <inheritdoc />
    public Task<IReadOnlyList<StorefrontGatewaySavedAddress>> GetMemberAddressesAsync(Guid companyId, string externalCustomerId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<StorefrontGatewaySavedAddress>>([]);

    /// <inheritdoc />
    public Task<string?> AddAddressAsync(Guid companyId, string externalCustomerId, StorefrontGatewayAddress address, CancellationToken cancellationToken = default)
        => Task.FromResult<string?>(null);

    /// <summary>Sohbette sipariş özeti ve onayı yoktur (yalnız sitenin ödeme sayfası sunulur); buraya gelinmez.</summary>
    public Task<StorefrontGatewayOrderResult> CreateOrderAsync(Guid companyId, StorefrontGatewayOrder order, CancellationToken cancellationToken = default)
        => throw StorefrontErrors.OrderWriteNotSupported(SiteName);

    /// <inheritdoc />
    public IReadOnlyList<StorefrontCancelStatus> CancelStatuses => SelectableCancelStatuses;

    /// <inheritdoc />
    public bool HasCancelRequestStatus => false;

    /// <inheritdoc />
    public StorefrontOrderCancelStage GetCancelStage(string statusKey, bool hasTrackingNumber)
        => StorefrontCancelStages.Resolve(statusKey, hasTrackingNumber, SelectableCancelStatuses, ClosedCancelStages);

    /// <inheritdoc />
    public async Task EnsureCancelReadyAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        bool canWrite;
        try
        {
            canWrite = await orderService.CanWriteOrdersAsync(companyId, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Shopify mağazasının izinleri okunamadı. Company={CompanyId}", companyId);
            throw StorefrontErrors.OrderCancelSiteUnreachable(SiteName);
        }

        if (!canWrite)
            throw StorefrontErrors.OrderCancelPermissionRequired(SiteName);
    }

    /// <inheritdoc />
    public async Task<StorefrontGatewayCancelResult?> CancelOrderAsync(Guid companyId, StorefrontGatewayCancelRequest request, CancellationToken cancellationToken = default)
    {
        if (await orderService.FindOrderAsync(companyId, request.OrderNumber, cancellationToken) is not { } order)
            return null;

        var statusKey = ShopifyOrderStatusKeys.Resolve(order);
        var stage = request.Restrict(statusKey, GetCancelStage(statusKey, order.MainPackage?.TrackingNumber is not null));
        // Pazaryerinden ya da başka bir uygulamadan gelen siparişin iptali oradan yapılır.
        if (stage == StorefrontOrderCancelStage.Cancellable && !order.IsFromOwnStore)
            stage = StorefrontOrderCancelStage.NotCancellable;
        if (stage != StorefrontOrderCancelStage.Cancellable)
            return ToCancelResult(order, stage, isChanged: false);
        if (request.IsRequestOnly)
            return ToCancelResult(order, StorefrontOrderCancelStage.CancelRequested, isChanged: true);

        // Yazma başladıktan sonra ziyaretçi sayfayı kapatsa da sonucu okunur.
        Exception? failure = null;
        try
        {
            await orderService.CancelOrderAsync(companyId, order.Id, CancelNote, CancellationToken.None);
        }
        catch (ShopifyRequestRejectedException ex)
        {
            logger.LogWarning(ex, "Shopify sipariş iptalini kabul etmedi. Company={CompanyId}, Status={Status}", companyId, statusKey);
            return ToCancelResult(order, StorefrontOrderCancelStage.NotCancellable, isChanged: false);
        }
        catch (Exception ex)
        {
            // Cevap gelmese de sipariş iptale gitmiş olabilir; sitedeki hâline bakılır.
            logger.LogWarning(ex, "Shopify sipariş iptalinin sonucu okunamadı, sipariş yeniden okunuyor. Company={CompanyId}", companyId);
            failure = ex;
        }

        if (await IsCancelledAsync(companyId, request.OrderNumber))
            return ToCancelResult(order, StorefrontOrderCancelStage.Cancelled, isChanged: true);
        if (failure is not null)
            throw new InvalidOperationException("Shopify sipariş iptalinin sonucu alınamadı.", failure);

        // Shopify iptali kabul etti ama henüz bitirmedi: müşteriye "iptal edildi" denmez, mağaza sonucunu kontrol eder.
        return ToCancelResult(order, StorefrontOrderCancelStage.CancelRequested, isChanged: true);
    }

    private async Task<bool> IsCancelledAsync(Guid companyId, string orderNumber)
    {
        for (var check = 0; check < CancelCheckCount; check++)
        {
            await Task.Delay(CancelCheckDelay);
            try
            {
                if (await orderService.FindOrderAsync(companyId, orderNumber) is { CancelledAt: not null })
                    return true;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Shopify'da iptal edilen sipariş yeniden okunamadı. Company={CompanyId}", companyId);
            }
        }
        return false;
    }

    private static StorefrontGatewayCancelResult ToCancelResult(ShopifySiteOrder order, StorefrontOrderCancelStage stage, bool isChanged)
        => new(stage, isChanged, order.IsPaid, IsExported: false);

    /// <summary>Sohbetten verilmiş sipariş olmadığı için ödeme takibi yoktur.</summary>
    public Task<StorefrontGatewayOrderState?> GetOrderStateAsync(Guid companyId, string externalOrderId, CancellationToken cancellationToken = default)
        => Task.FromResult<StorefrontGatewayOrderState?>(null);
}
