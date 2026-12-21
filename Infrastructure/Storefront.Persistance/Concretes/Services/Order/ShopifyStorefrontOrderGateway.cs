using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Geography;

namespace Storefront.Persistance.Concretes.Services.Order;

/// <summary>
/// Shopify'da sipariş iki yolla verilir. Kartla ödemede sohbet siteye sipariş yazmaz: ödeme adımında widget ürünleri sitenin kendi
/// sepetine taşır (widget.js → SITE_CARTS, Shopify'ın /cart/add.js'i) ve sitenin ödeme sayfasını açar; yöntemleri, kargoyu ve kuponu
/// Shopify'ın ödeme sayfası sunar. Havale / EFT ve kapıda ödemede sipariş sohbette tamamlanır ve Shopify'a ödemesi beklenen sipariş
/// olarak yazılır (orderCreate, izin <c>write_orders</c>): müşteri telefonuyla (yoksa e-postasıyla) bulunur ya da açılır, adres
/// siparişle gider, ödeme yöntemi siparişte bekleyen ödeme satırının adıdır. Mağaza ayarı kaydetmediyse yalnız sitenin ödeme sayfası
/// açıktır (<see cref="PrefersSiteCheckout"/>). Üyenin siparişleri ve kayıtlı adresleri okunmaz. Verilmiş sipariş sohbetten iptal
/// edilebilir; "iptal talebi" durumu Shopify'da yoktur.
/// </summary>
public class ShopifyStorefrontOrderGateway(
    IShopifyOrderService orderService,
    IStorefrontRepository<StorefrontOrder> orderRepository,
    StorefrontGatewayRequestLog requestLog,
    ILogger<ShopifyStorefrontOrderGateway> logger) : IStorefrontOrderGateway, IStorefrontOrderCancelGateway
{
    private const string SiteName = "Shopify";
    /// <summary>Siparişe etiket olarak yazılan kaynak (Shopify siparişin satış kanalını bağlantının uygulamasından alır).</summary>
    private const string DefaultSource = "Sohbet asistanı";
    private const string CountryCode = "TR";
    private const string ShippingTitle = "Kargo";
    private const string PaymentFeeTitle = "Kapıda ödeme ücreti";
    private const string DiscountTitle = "İndirim";
    private const string NoteTitle = "Sohbet asistanından verildi.";
    /// <summary>Shopify'daki siparişin geçmişine yazılan not.</summary>
    private const string CancelNote = "Müşteri, site asistanıyla sohbetinden iptal etti.";
    /// <summary>Shopify'ın hesapladığı toplam yuvarlamadan bu kadar farklı olabilir.</summary>
    private const decimal TotalTolerance = 0.05m;
    /// <summary>Shopify iptali sırayla yapar: bitene kadar sipariş en fazla bu kadar kez, bu aralıkla yeniden okunur.</summary>
    private const int CancelCheckCount = 5;
    private static readonly TimeSpan CancelCheckDelay = TimeSpan.FromSeconds(2);
    /// <summary>Ziyaretçi beklerken müşteri aranırken: site yavaşsa sipariş yeni müşteriyle yazılır.</summary>
    private static readonly TimeSpan LookupTimeout = TimeSpan.FromSeconds(8);

    /// <summary>
    /// Sohbette siparişi yazılan yöntemler ve siparişte görünen adları. Adlar Sipariş Takip &amp; İade ve E-Ticaret SMS'in yöntemi
    /// tanıdığı sözcükleri taşır ("havale", "kapıda"). Shopify yöntemi sayıyla tanımaz; sayı yalnız yöntemin sunulabildiğini gösterir.
    /// </summary>
    private static readonly Dictionary<string, (int Type, string Name)> PaymentMethods = new(StringComparer.Ordinal)
    {
        [StorefrontCodes.PaymentMethods.BankTransfer] = (1, "Havale / EFT"),
        [StorefrontCodes.PaymentMethods.CashOnDeliveryCash] = (2, "Kapıda Ödeme (Nakit)"),
        [StorefrontCodes.PaymentMethods.CashOnDeliveryCard] = (3, "Kapıda Ödeme (Kredi Kartı)"),
    };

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

    /// <inheritdoc />
    public string DefaultOrderSource => DefaultSource;

    /// <summary>Sepetin siteye taşındığı ve siparişin Shopify'a yazıldığı, mağazanın kendi sitesinde bir kez denenmeli; kapalı başlar.</summary>
    public bool IsEnabledByDefault => false;

    /// <inheritdoc />
    public bool UsesPlatformCodes => false;

    /// <inheritdoc />
    public bool CanReadMemberOrders => false;

    /// <inheritdoc />
    public bool SupportsSiteCheckout => true;

    /// <summary>Havale ve kapıda ödeme sonradan eklendi; açık siparişlerin yöntemleri mağaza açmadan değişmez.</summary>
    public bool PrefersSiteCheckout => true;

    /// <summary>Kaynak Shopify'da siparişin etiketidir; her ad yazılabilir.</summary>
    public bool AcceptsNewOrderSource => true;

    /// <inheritdoc />
    public async Task EnsureReadyAsync(Guid companyId, IReadOnlyCollection<StorefrontGatewayPaymentMethod> paymentMethods, CancellationToken cancellationToken = default)
    {
        // Yalnız sitenin ödeme sayfası açıksa siteye sipariş yazılmaz, denetlenecek bir şey yoktur.
        if (paymentMethods.Count == 0)
            return;

        bool canWrite;
        try
        {
            canWrite = await orderService.CanWriteOrdersAsync(companyId, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Shopify mağazasının izinleri okunamadı. Company={CompanyId}", companyId);
            throw StorefrontErrors.OrderSiteUnreachable(SiteName);
        }

        if (!canWrite)
            throw StorefrontErrors.OrderWritePermissionRequired(SiteName);
        if (await orderService.SupportsOrderCreateAsync(companyId, cancellationToken) == false)
            throw StorefrontErrors.OrderApiVersionUnsupported(SiteName);
    }

    /// <summary>Shopify'da kaynak listesi yoktur; mağaza etiketin adını yazar.</summary>
    public Task<IReadOnlyList<string>> GetOrderSourcesAsync(Guid companyId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<string>>([]);

    /// <inheritdoc />
    public int? GetDefaultPaymentType(string paymentMethodCode)
        => PaymentMethods.TryGetValue(paymentMethodCode, out var method) ? method.Type : null;

    /// <summary>Müşteri telefonuyla, yoksa e-postasıyla aranır; bulunamazsa sipariş açılırken Shopify'da açılır.</summary>
    public async Task<string?> EnsureCustomerAsync(Guid companyId, StorefrontGatewayCustomer customer, string? knownExternalId, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(knownExternalId))
            return knownExternalId;

        try
        {
            using var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limited.CancelAfter(LookupTimeout);
            return NumericPart(await orderService.FindCustomerIdAsync(companyId, InternationalPhone(customer.MobilePhone), customer.Email, limited.Token));
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Sohbet müşterisi Shopify'da aranamadı, sipariş yeni müşteriyle yazılacak. Company={CompanyId}", companyId);
            return null;
        }
    }

    /// <summary>Üye siteden aranmaz; kartla ödemede müşteri bilgilerini Shopify'ın ödeme sayfasında girer.</summary>
    public Task<StorefrontGatewayMember?> FindMemberByPhoneAsync(Guid companyId, string mobilePhone, CancellationToken cancellationToken = default, TimeSpan? timeout = null)
        => Task.FromResult<StorefrontGatewayMember?>(null);

    /// <inheritdoc />
    public Task<bool> IsMemberPhoneAsync(Guid companyId, string externalCustomerId, string mobilePhone, CancellationToken cancellationToken = default)
        => Task.FromResult(false);

    /// <inheritdoc />
    public Task<IReadOnlyList<StorefrontGatewaySavedAddress>> GetMemberAddressesAsync(Guid companyId, string externalCustomerId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<StorefrontGatewaySavedAddress>>([]);

    /// <summary>Shopify adresi siparişle birlikte alır; müşteriye ayrıca adres eklenmez.</summary>
    public Task<string?> AddAddressAsync(Guid companyId, string externalCustomerId, StorefrontGatewayAddress address, CancellationToken cancellationToken = default)
        => Task.FromResult<string?>(null);

    /// <inheritdoc />
    public async Task<StorefrontGatewayOrderResult> CreateOrderAsync(Guid companyId, StorefrontGatewayOrder order, CancellationToken cancellationToken = default)
    {
        if (!PaymentMethods.TryGetValue(order.Payment.MethodCode, out var payment))
            return Rejected("Seçilen ödeme yöntemiyle Shopify'a sipariş yazılamaz.");

        var request = new ShopifyOrderCreateRequest(
            order.CurrencyCode.ToUpperInvariant(),
            order.ExternalCustomerId,
            new ShopifyOrderCreateCustomer(order.Customer.FirstName, order.Customer.LastName, InternationalPhone(order.Customer.MobilePhone), order.Customer.Email),
            ToAddress(order),
            order.Lines.Select(l => new ShopifyOrderCreateLine(l.ExternalVariantId, l.Quantity, l.UnitPrice)).ToList(),
            ToShippingLines(order.ShippingTotal, order.Payment.Fee),
            order.DiscountTotal > 0 ? new ShopifyOrderCreateCharge(order.CouponCode ?? DiscountTitle, order.DiscountTotal) : null,
            payment.Name,
            order.GrandTotal,
            order.Note is { Length: > 0 } note ? $"{NoteTitle} Ödeme: {payment.Name}. Müşteri notu: {note}" : $"{NoteTitle} Ödeme: {payment.Name}.",
            [string.IsNullOrWhiteSpace(order.SourceName) ? DefaultSource : order.SourceName.Trim()]);

        var stopwatch = Stopwatch.StartNew();
        ShopifyCreatedOrder? created = null;
        string? error = null;
        try
        {
            created = await orderService.CreateOrderAsync(companyId, request, cancellationToken);
            return new StorefrontGatewayOrderResult(
                true, created.Id, created.Number, null, NumericPart(created.CustomerId), CheckDifference(order, created));
        }
        catch (ShopifyRequestRejectedException ex)
        {
            error = ex.Message;
            return Rejected(ex.Message);
        }
        catch (Exception ex)
        {
            // Sipariş açılmış olabilir: hata çağırana ulaşır, sipariş yeniden gönderilmez.
            error = ex.Message;
            throw;
        }
        finally
        {
            await requestLog.WriteAsync(
                companyId, ProviderCode, "storefront_save_order",
                new
                {
                    customerId = order.ExternalCustomerId,
                    payment = payment.Name,
                    paymentFee = order.Payment.Fee,
                    shipping = order.ShippingTotal,
                    discount = order.DiscountTotal,
                    total = order.GrandTotal,
                    lines = order.Lines.Select(l => new { variantId = l.ExternalVariantId, l.Quantity, l.UnitPrice }),
                },
                created is null ? null : new { orderId = created.Id, created.Number, created.Total, created.FinancialStatus },
                error, created is not null, stopwatch.ElapsedMilliseconds);
        }
    }

    /// <inheritdoc />
    public async Task<StorefrontGatewayOrderState?> GetOrderStateAsync(Guid companyId, string externalOrderId, CancellationToken cancellationToken = default)
        => await orderService.GetOrderPaymentStateAsync(companyId, externalOrderId, cancellationToken) is { } state
            ? new StorefrontGatewayOrderState(
                IsPaid: state.FinancialStatus is "PAID" or "PARTIALLY_REFUNDED",
                IsClosed: state.CancelledAt is not null || state.FinancialStatus is "REFUNDED" or "VOIDED",
                IsAwaitingPayment: state.FinancialStatus is "PENDING" or "PARTIALLY_PAID"
                    && state.FulfillmentStatus is null or ShopifyOrderStatusKeys.Unfulfilled)
            : null;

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
        // Pazaryerinden ya da başka bir uygulamadan gelen siparişin iptali oradan yapılır; sohbetten yazılan sipariş bağlantının
        // uygulamasından gelmiş görünür, o da iptal edilebilir.
        if (stage == StorefrontOrderCancelStage.Cancellable && !order.IsFromOwnStore && !await IsChatOrderAsync(companyId, order.Id, cancellationToken))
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

    /// <summary>Sipariş sohbetten yazıldı (kimliği bu şirketin sohbet siparişlerinde).</summary>
    private Task<bool> IsChatOrderAsync(Guid companyId, string orderId, CancellationToken cancellationToken)
        => orderRepository
            .GetWhere(o => o.CompanyId == companyId && o.ExternalOrderId == orderId, tracking: false)
            .AnyAsync(cancellationToken);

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

    private static StorefrontGatewayOrderResult Rejected(string error) => new(false, null, null, error);

    /// <summary>
    /// Adres Türkiye'dedir: ilçe şehir alanına, il kodu ("TR-34", plaka numarası) il alanına yazılır. İl bilinmiyorsa (kod
    /// bulunamadı) şehir alanı ilçe ve ili birlikte taşır.
    /// </summary>
    private static ShopifyOrderCreateAddress ToAddress(StorefrontGatewayOrder order)
    {
        var address = order.ShippingAddress;
        var (firstName, lastName) = StorefrontGatewayRules.SplitRecipient(address.RecipientName, order.Customer);
        var province = StorefrontProvinces.Find(address.City);
        return new ShopifyOrderCreateAddress(
            firstName,
            lastName,
            InternationalPhone(address.RecipientPhone.Length > 0 ? address.RecipientPhone : order.Customer.MobilePhone),
            address.AddressLine,
            province is null ? $"{address.District} / {address.City}" : address.District,
            province?.Code.Replace('.', '-'),
            CountryCode,
            address.ZipCode);
    }

    /// <summary>
    /// Kargo satırı mağazanın Ayarlar'da girdiği ücrettir (girmediyse ya da kargo ücretsizse 0); kapıda ödeme ücreti ikinci kargo
    /// satırıdır.
    /// </summary>
    private static List<ShopifyOrderCreateCharge> ToShippingLines(decimal shippingTotal, decimal paymentFee)
    {
        var lines = new List<ShopifyOrderCreateCharge> { new(ShippingTitle, shippingTotal) };
        if (paymentFee > 0)
            lines.Add(new ShopifyOrderCreateCharge(PaymentFeeTitle, paymentFee));
        return lines;
    }

    /// <summary>Açılan siparişin mağazanın düzeltmesi gereken farkı: Shopify'ın toplamı başka ya da ödeme alınmış görünüyor.</summary>
    private static string? CheckDifference(StorefrontGatewayOrder order, ShopifyCreatedOrder created)
    {
        var differences = new List<string>();
        if (created.Total is { } total && Math.Abs(total - order.GrandTotal) > TotalTolerance)
            differences.Add($"müşteri {Amount(order.GrandTotal)} {order.CurrencyCode} onayladı, Shopify'da toplam {Amount(total)} {order.CurrencyCode}");
        if (created.FinancialStatus is "PAID")
            differences.Add("ödeme alınmadığı hâlde sipariş Shopify'da ödenmiş görünüyor");
        return differences.Count == 0 ? null : $"Sipariş Shopify'da açıldı ama kontrol edin: {string.Join("; ", differences)}.";
    }

    private static string Amount(decimal amount) => amount.ToString("N2", CultureInfo.GetCultureInfo("tr-TR"));

    /// <summary>5XXXXXXXXX → +905XXXXXXXXX (Shopify telefonu uluslararası biçimde ister).</summary>
    private static string InternationalPhone(string mobilePhone) => "+90" + mobilePhone;

    /// <summary>Shopify kimliğinin ("gid://shopify/Customer/123") sayısal kısmı; boşsa null.</summary>
    private static string? NumericPart(string? id)
        => string.IsNullOrWhiteSpace(id) ? null : id.Trim()[(id.Trim().LastIndexOf('/') + 1)..];
}
