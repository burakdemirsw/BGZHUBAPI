using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Storefront.Application.DTOs.Order;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services.Order;

/// <summary>
/// ikas'a sipariş yazar (createOrderWithTransactions). Üye ve adres ayrıca açılmaz: ikas siparişle birlikte, müşterinin
/// e-postasıyla bulur ya da kendisi açar. Havale ve kapıda ödeme yazılır; kartla ödeme yoktur. Ödeme yöntemlerinin kimliği
/// mağazada tanımlı yöntemlerden okunur. Siparişin iptali satırlarının iptalidir (cancelOrderLine); "iptal talebi" durumu ikas'ta
/// API ile yazılamaz.
/// </summary>
public class IkasStorefrontOrderGateway(
    IIkasService ikasService,
    StorefrontGatewayRequestLog requestLog,
    IMemoryCache cache,
    ILogger<IkasStorefrontOrderGateway> logger) : IStorefrontOrderGateway, IStorefrontOrderCancelGateway
{
    private const string SiteName = "ikas";
    private const string DefaultSource = "Web sitesi";
    private const string ShippingTitle = "Kargo";
    private const string PaymentFeeTitle = "Kapıda ödeme ücreti";
    private const string NoteTitle = "Sohbet asistanından verildi.";
    /// <summary>Telefonla arananlar arasında en fazla bu kadar müşteriye bakılır.</summary>
    private const int MaxMemberMatches = 20;
    /// <summary>
    /// Sipariş açılırken alınmış para: havalede ve kapıda ödemede yoktur. ikas gönderilen tutarı tahsil edilmiş sayar; toplam
    /// yazılırsa sipariş "Ödendi" açılır.
    /// </summary>
    private const decimal CollectedAmount = 0m;
    /// <summary>ikas'ın hesapladığı toplam yuvarlamadan bu kadar farklı olabilir.</summary>
    private const decimal TotalTolerance = 0.05m;
    /// <summary>Ziyaretçi beklerken yapılan okumalar: site yavaşsa sohbet bekletilmez, üye bulunamamış gibi devam edilir.</summary>
    private static readonly TimeSpan LookupTimeout = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan SetupLifetime = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan RegionLifetime = TimeSpan.FromDays(1);

    /// <summary>İl / ilçe ikas'ta bulunamazsa adres yalnız adlarıyla gönderilir; ülke sabittir.</summary>
    private static readonly IkasAddressRegion UnknownRegion =
        new(new IkasOrderAddressRef { Name = "Türkiye", Iso2 = "TR", Iso3 = "TUR" }, null, null, null);

    /// <summary>Sohbetteki ödeme yönteminin ikas'taki türü; listede olmayan yöntem (kartla ödeme) ikas'ta sunulmaz.</summary>
    private static readonly Dictionary<string, PaymentMethodTypeEnum> PaymentTypes = new(StringComparer.Ordinal)
    {
        [StorefrontCodes.PaymentMethods.BankTransfer] = PaymentMethodTypeEnum.MONEY_ORDER,
        [StorefrontCodes.PaymentMethods.CashOnDeliveryCash] = PaymentMethodTypeEnum.CASH_ON_DELIVERY,
        [StorefrontCodes.PaymentMethods.CashOnDeliveryCard] = PaymentMethodTypeEnum.CREDIT_CARD_ON_DELIVERY,
    };

    /// <summary>Pazaryeri ve reklam kanalları kaynak olarak önerilmez: sipariş oradan gelmiş gibi görünürdü.</summary>
    private static readonly string[] OwnChannelTypes = [IkasSalesChannel.StorefrontType, "B2B_STOREFRONT", "ADMIN", "POS"];

    /// <summary>Paketi hazırlanmış siparişin iptalini ikas, paketi iptal edilmeden kabul etmeyebilir.</summary>
    private const string PackedOrderNote = "ikas paketlenmiş siparişin iptalini kabul etmezse müşteri mağazanıza yönlendirilir.";

    /// <summary>Mağazanın iptaline izin verebildiği durumlar (<see cref="IkasOrderStatusKeys"/>).</summary>
    private static readonly IReadOnlyList<StorefrontCancelStatus> SelectableCancelStatuses =
    [
        new(IkasOrderStatusKeys.WaitingPayment, "Ödemesi alınmamış, hazırlanmamış (havale, kapıda ödeme)", IsRecommended: true),
        new(IkasOrderStatusKeys.Unfulfilled, "Ödendi, hazırlanmamış", IsRecommended: true),
        new(IkasOrderStatusKeys.ReadyForShipment, "Kargoya hazır", IsRecommended: false, PackedOrderNote),
        new(IkasOrderStatusKeys.ReadyForPickUp, "Teslim almaya hazır", IsRecommended: false, PackedOrderNote),
    ];

    private static readonly Dictionary<string, StorefrontOrderCancelStage> ClosedCancelStages = new(StringComparer.Ordinal)
    {
        [IkasOrderStatusKeys.CancelRequested] = StorefrontOrderCancelStage.CancelRequested,
        [IkasOrderStatusKeys.Cancelled] = StorefrontOrderCancelStage.Cancelled,
    };

    /// <summary>İptal ya da iade edilmiş (edilmekte olan) satırlar; yeniden iptal edilmez.</summary>
    private static readonly HashSet<OrderLineItemStatusEnum> ClosedLineStatuses =
    [
        OrderLineItemStatusEnum.CANCELLED,
        OrderLineItemStatusEnum.CANCEL_REQUESTED,
        OrderLineItemStatusEnum.REFUNDED,
        OrderLineItemStatusEnum.REFUND_REQUESTED,
        OrderLineItemStatusEnum.REFUND_REQUEST_ACCEPTED,
    ];

    /// <inheritdoc />
    public string ProviderCode => StorefrontCodes.SourceProviders.Ikas;

    /// <inheritdoc />
    public string DefaultOrderSource => DefaultSource;

    /// <inheritdoc />
    public bool IsEnabledByDefault => false;

    /// <inheritdoc />
    public bool UsesPlatformCodes => false;

    /// <inheritdoc />
    public bool CanReadMemberOrders => false;

    /// <inheritdoc />
    public bool SupportsSiteCheckout => false;

    /// <summary>Kaynak ikas'taki satış kanalıdır (<see cref="FindChannel"/>).</summary>
    public bool AcceptsNewOrderSource => false;

    /// <inheritdoc />
    public async Task EnsureReadyAsync(Guid companyId, IReadOnlyCollection<StorefrontGatewayPaymentMethod> paymentMethods, CancellationToken cancellationToken = default)
    {
        IkasOrderSetup setup;
        try
        {
            // Mağaza ikas'ta izni ya da yöntemi az önce açmış olabilir; saklanan bilgiye bakılmaz.
            setup = await ReadSetupAsync(companyId, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "ikas mağazasının sipariş bilgileri okunamadı. Company={CompanyId}", companyId);
            throw StorefrontErrors.OrderSiteUnreachable(SiteName);
        }

        if (setup.CanWriteOrders == false)
            throw StorefrontErrors.OrderWritePermissionRequired(SiteName);
        if (FindChannel(setup, sourceName: null) is not { } channel)
            throw StorefrontErrors.OrderSalesChannelMissing(SiteName);

        var missing = paymentMethods.Where(m => FindPaymentGateway(setup, channel, m.Code) is null).Select(m => m.Name).ToList();
        if (missing.Count > 0)
            throw StorefrontErrors.OrderPaymentMethodsMissing(SiteName, string.Join(", ", missing));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetOrderSourcesAsync(Guid companyId, CancellationToken cancellationToken = default)
        => (await ikasService.GetSalesChannelsAsync(companyId, cancellationToken))
            .Where(c => OwnChannelTypes.Contains(c.Type, StringComparer.OrdinalIgnoreCase))
            .OrderBy(c => Array.FindIndex(OwnChannelTypes, t => string.Equals(t, c.Type, StringComparison.OrdinalIgnoreCase)))
            .Select(c => c.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>ikas ödeme yöntemini sayıyla tanımaz; dönen sayı yalnız yöntemin sunulabildiğini gösterir.</summary>
    public int? GetDefaultPaymentType(string paymentMethodCode)
        => PaymentTypes.TryGetValue(paymentMethodCode, out var type) ? (int)type : null;

    /// <inheritdoc />
    public async Task<string?> EnsureCustomerAsync(Guid companyId, StorefrontGatewayCustomer customer, string? knownExternalId, CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(knownExternalId))
            return knownExternalId;

        try
        {
            return (await FindMemberByPhoneAsync(companyId, customer.MobilePhone, cancellationToken))?.ExternalId;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Sipariş müşterinin e-postasıyla yazılır; ikas aynı e-postalı müşteriyi kendisi bulur.
            logger.LogWarning(ex, "Sohbet müşterisi ikas'ta telefonuyla aranamadı, e-postasıyla yazılacak. Company={CompanyId}", companyId);
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<StorefrontGatewayMember?> FindMemberByPhoneAsync(Guid companyId, string mobilePhone, CancellationToken cancellationToken = default, TimeSpan? timeout = null)
    {
        // ikas numarayı yazıldığı gibi saklar; olası yazımları birlikte aranır.
        var query = new IkasCustomerQuery(Limit: MaxMemberMatches, Phones: [$"+90{mobilePhone}", $"90{mobilePhone}", $"0{mobilePhone}", mobilePhone]);
        var customers = await ReadCustomersAsync(companyId, query, timeout ?? LookupTimeout, cancellationToken);
        return customers
            .Where(c => IsActiveWithPhone(c, mobilePhone))
            .OrderByDescending(c => ToSavedAddresses(c).Count > 0)
            .ThenByDescending(c => c.LastOrderDate ?? c.UpdatedAt ?? c.CreatedAt ?? 0)
            .Select(c => new StorefrontGatewayMember(c.Id, c.FirstName, c.LastName, c.Email))
            .FirstOrDefault();
    }

    /// <inheritdoc />
    public async Task<bool> IsMemberPhoneAsync(Guid companyId, string externalCustomerId, string mobilePhone, CancellationToken cancellationToken = default)
        => await ReadCustomerAsync(companyId, externalCustomerId, cancellationToken) is { } customer && IsActiveWithPhone(customer, mobilePhone);

    /// <inheritdoc />
    public async Task<IReadOnlyList<StorefrontGatewaySavedAddress>> GetMemberAddressesAsync(Guid companyId, string externalCustomerId, CancellationToken cancellationToken = default)
        => await ReadCustomerAsync(companyId, externalCustomerId, cancellationToken) is { } customer ? ToSavedAddresses(customer) : [];

    /// <summary>ikas adresi siparişle birlikte alır; müşteriye ayrıca adres eklenmez.</summary>
    public Task<string?> AddAddressAsync(Guid companyId, string externalCustomerId, StorefrontGatewayAddress address, CancellationToken cancellationToken = default)
        => Task.FromResult<string?>(null);

    /// <inheritdoc />
    public async Task<StorefrontGatewayOrderResult> CreateOrderAsync(Guid companyId, StorefrontGatewayOrder order, CancellationToken cancellationToken = default)
    {
        // Sipariş gönderilmeden önceki okumalar: burada çıkan hata siparişin açılmadığı anlamına gelir.
        IkasOrderSetup setup;
        try
        {
            setup = await GetSetupAsync(companyId, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "ikas mağazasının sipariş bilgileri okunamadı, sipariş gönderilmedi. Company={CompanyId}", companyId);
            return Rejected("ikas mağazasının satış kanalı ve ödeme yöntemleri okunamadı: " + ex.Message);
        }

        if (FindChannel(setup, order.SourceName) is not { } channel)
            return Rejected("ikas'ta web sitesi satış kanalı bulunamadı.");
        if (FindPaymentGateway(setup, channel, order.Payment.MethodCode) is not { } paymentGateway)
            return Rejected("Seçilen ödeme yöntemi ikas mağazasında bulunamadı.");

        var request = new IkasCreateOrderRequest(
            channel.Id,
            order.CurrencyCode.ToUpperInvariant(),
            order.ExternalCustomerId,
            order.Customer.Email,
            order.Customer.FirstName,
            order.Customer.LastName,
            await ToAddressAsync(companyId, order, cancellationToken),
            order.Lines.Select(l => new IkasCreateOrderLine(l.ExternalVariantId, l.Quantity, l.UnitPrice)).ToList(),
            ToShippingLines(order.ShippingTotal, order.Payment.Fee),
            order.DiscountTotal > 0 ? new IkasCreateOrderCharge(order.CouponCode ?? "İndirim", order.DiscountTotal) : null,
            paymentGateway.Id,
            CollectedAmount,
            order.Note is { Length: > 0 } note ? $"{NoteTitle} Müşteri notu: {note}" : NoteTitle);

        var stopwatch = Stopwatch.StartNew();
        IkasCreatedOrder? created = null;
        string? error = null;
        try
        {
            created = await ikasService.CreateOrderAsync(companyId, request, cancellationToken);
            return new StorefrontGatewayOrderResult(
                true, created.Id, created.OrderNumber, null, created.CustomerId, CheckDifference(order, created));
        }
        catch (IkasRequestRejectedException ex)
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
                    channel = channel.Name,
                    customerId = order.ExternalCustomerId,
                    payment = paymentGateway.Type.ToString(),
                    paymentFee = order.Payment.Fee,
                    shipping = order.ShippingTotal,
                    discount = order.DiscountTotal,
                    total = order.GrandTotal,
                    lines = order.Lines.Select(l => new { variantId = l.ExternalVariantId, l.Quantity, l.UnitPrice }),
                },
                created is null ? null : new { orderId = created.Id, created.OrderNumber, created.TotalPrice, paymentStatus = created.PaymentStatus?.ToString() },
                error, created is not null, stopwatch.ElapsedMilliseconds);
        }
    }

    /// <inheritdoc />
    public async Task<StorefrontGatewayOrderState?> GetOrderStateAsync(Guid companyId, string externalOrderId, CancellationToken cancellationToken = default)
    {
        var page = await ikasService.GetOrdersAsync(companyId, new IkasOrderQuery(Limit: 1, OrderId: externalOrderId), cancellationToken);
        return page.Orders.FirstOrDefault(o => o.Id == externalOrderId) is { } order ? ToState(order) : null;
    }

    internal static StorefrontGatewayOrderState ToState(IkasOrder order) => new(
        IsPaid: order.OrderPaymentStatus is OrderPaymentStatusEnum.PAID or OrderPaymentStatusEnum.OVER_PAID,
        IsClosed: order.Status is OrderStatusEnum.CANCELLED or OrderStatusEnum.REFUNDED,
        IsAwaitingPayment: order.OrderPaymentStatus is OrderPaymentStatusEnum.WAITING or OrderPaymentStatusEnum.PARTIALLY_PAID
            && (string.IsNullOrEmpty(order.OrderPackageStatus) || order.OrderPackageStatus == "UNFULFILLED"));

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
        IkasOrderSetup setup;
        try
        {
            setup = await ReadSetupAsync(companyId, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "ikas mağazasının izinleri okunamadı. Company={CompanyId}", companyId);
            throw StorefrontErrors.OrderCancelSiteUnreachable(SiteName);
        }

        if (setup.CanWriteOrders == false)
            throw StorefrontErrors.OrderCancelPermissionRequired(SiteName);
    }

    /// <inheritdoc />
    public async Task<StorefrontGatewayCancelResult?> CancelOrderAsync(Guid companyId, StorefrontGatewayCancelRequest request, CancellationToken cancellationToken = default)
    {
        if (await FindOrderByNumberAsync(companyId, request.OrderNumber, cancellationToken) is not { } order)
            return null;

        var statusKey = IkasOrderStatusKeys.Resolve(order);
        var stage = request.Restrict(statusKey, GetCancelStage(statusKey, HasTrackingNumber(order)));
        var lines = OpenLines(order);
        if (stage == StorefrontOrderCancelStage.Cancellable && (lines.Count == 0 || !await IsFromOwnChannelAsync(companyId, order, cancellationToken)))
            stage = StorefrontOrderCancelStage.NotCancellable;
        if (stage != StorefrontOrderCancelStage.Cancellable)
            return ToCancelResult(order, stage, isChanged: false);
        if (request.IsRequestOnly)
            return ToCancelResult(order, StorefrontOrderCancelStage.CancelRequested, isChanged: true);

        try
        {
            // Yazma başladıktan sonra ziyaretçi sayfayı kapatsa da sonucu okunur.
            await ikasService.CancelOrderLinesAsync(companyId, order.Id, lines, CancellationToken.None);
        }
        catch (IkasRequestRejectedException ex)
        {
            logger.LogWarning(ex, "ikas sipariş iptalini kabul etmedi. Company={CompanyId}, Status={Status}", companyId, statusKey);
            return ToCancelResult(order, StorefrontOrderCancelStage.NotCancellable, isChanged: false);
        }
        catch (Exception ex)
        {
            // Cevap gelmese de sipariş iptal olmuş olabilir; sitedeki hâline bakılır.
            logger.LogWarning(ex, "ikas sipariş iptalinin sonucu okunamadı, sipariş yeniden okunuyor. Company={CompanyId}", companyId);
            var current = await FindOrderByNumberAsync(companyId, request.OrderNumber, CancellationToken.None);
            if (current is null || (current.Status != OrderStatusEnum.CANCELLED && OpenLines(current).Count > 0))
                throw;
        }

        return ToCancelResult(order, StorefrontOrderCancelStage.Cancelled, isChanged: true);
    }

    private async Task<IkasOrder?> FindOrderByNumberAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken)
        => (await ikasService.GetOrderByOrderNumberAsync(companyId, orderNumber, cancellationToken))
            .FirstOrDefault(o => string.Equals(o.OrderNumber?.Trim(), orderNumber, StringComparison.OrdinalIgnoreCase));

    private static List<IkasCancelOrderLine> OpenLines(IkasOrder order)
        => order.OrderLineItems
            .Where(l => l.Quantity > 0 && !(l.Status is { } status && ClosedLineStatuses.Contains(status)))
            .Select(l => new IkasCancelOrderLine(l.Id, l.Quantity, l.FinalPrice ?? l.Price ?? 0m))
            .ToList();

    private static bool HasTrackingNumber(IkasOrder order)
        => order.OrderPackages.Any(p => !string.IsNullOrWhiteSpace(p.TrackingInfo?.TrackingNumber));

    /// <summary>Pazaryerinden gelen siparişin iptali o pazaryerinden yapılır; kanalı bulunamayan sipariş de iptal edilmez.</summary>
    private async Task<bool> IsFromOwnChannelAsync(Guid companyId, IkasOrder order, CancellationToken cancellationToken)
    {
        var channelId = order.SalesChannel?.Id;
        return (await GetSetupAsync(companyId, cancellationToken)).Channels
            .Any(c => c.Id == channelId && OwnChannelTypes.Contains(c.Type, StringComparer.OrdinalIgnoreCase));
    }

    private static StorefrontGatewayCancelResult ToCancelResult(IkasOrder order, StorefrontOrderCancelStage stage, bool isChanged) => new(
        stage,
        isChanged,
        IsPaid: order.OrderPaymentStatus is OrderPaymentStatusEnum.PAID or OrderPaymentStatusEnum.OVER_PAID or OrderPaymentStatusEnum.PARTIALLY_PAID,
        IsExported: false);

    private static StorefrontGatewayOrderResult Rejected(string error) => new(false, null, null, error);

    /// <summary>Açılan siparişin mağazanın düzeltmesi gereken farkı: ikas'ın toplamı başka ya da ödeme alınmış görünüyor.</summary>
    private static string? CheckDifference(StorefrontGatewayOrder order, IkasCreatedOrder created)
    {
        var differences = new List<string>();
        if (created.TotalPrice is { } total && Math.Abs(total - order.GrandTotal) > TotalTolerance)
            differences.Add($"müşteri {Amount(order.GrandTotal)} {order.CurrencyCode} onayladı, ikas'ta toplam {Amount(total)} {order.CurrencyCode}");
        if (created.PaymentStatus is OrderPaymentStatusEnum.PAID or OrderPaymentStatusEnum.OVER_PAID)
            differences.Add("ödeme alınmadığı hâlde sipariş ikas'ta ödenmiş görünüyor");
        return differences.Count == 0 ? null : $"Sipariş ikas'ta açıldı ama kontrol edin: {string.Join("; ", differences)}.";
    }

    private static string Amount(decimal amount) => amount.ToString("N2", CultureInfo.GetCultureInfo("tr-TR"));

    /// <summary>
    /// Kargo satırı mağazanın Ayarlar'da girdiği ücrettir (girmediyse ya da kargo ücretsizse 0); ikas'ta kapıda ödeme ücretinin ayrı
    /// alanı yoktur, ikinci kargo satırıdır.
    /// </summary>
    private static List<IkasCreateOrderCharge> ToShippingLines(decimal shippingTotal, decimal paymentFee)
    {
        var lines = new List<IkasCreateOrderCharge> { new(ShippingTitle, shippingTotal) };
        if (paymentFee > 0)
            lines.Add(new IkasCreateOrderCharge(PaymentFeeTitle, paymentFee));
        return lines;
    }

    private async Task<IkasCreateOrderAddress> ToAddressAsync(Guid companyId, StorefrontGatewayOrder order, CancellationToken cancellationToken)
    {
        var address = order.ShippingAddress;
        var (firstName, lastName) = SplitRecipient(address.RecipientName, order.Customer);
        return new IkasCreateOrderAddress(
            firstName,
            lastName,
            "+90" + (address.RecipientPhone.Length > 0 ? address.RecipientPhone : order.Customer.MobilePhone),
            address.AddressLine,
            address.ZipCode,
            address.City,
            address.District,
            await GetRegionAsync(companyId, address.City, address.District, cancellationToken));
    }

    /// <summary>ikas adres için ad ve soyadı ayrı ister; tek kelimelik alıcıda soyadı müşterininkidir.</summary>
    private static (string FirstName, string LastName) SplitRecipient(string recipientName, StorefrontGatewayCustomer customer)
    {
        var name = recipientName.Trim();
        var space = name.LastIndexOf(' ');
        return name.Length == 0 ? (customer.FirstName, customer.LastName)
            : space < 0 ? (name, customer.LastName)
            : (name[..space].TrimEnd(), name[(space + 1)..]);
    }

    private async Task<IkasAddressRegion> GetRegionAsync(Guid companyId, string city, string district, CancellationToken cancellationToken)
    {
        // İl ve ilçeler bütün mağazalarda aynıdır.
        var key = $"storefront-ikas-region:{city}|{district}";
        if (cache.TryGetValue(key, out IkasAddressRegion? cached) && cached is not null)
            return cached;

        try
        {
            var region = await ikasService.FindAddressRegionAsync(companyId, city, district, cancellationToken);
            return region is null ? UnknownRegion : cache.Set(key, region, RegionLifetime);
        }
        catch (Exception ex)
        {
            // Adres adlarıyla da kabul edilir; sipariş bu yüzden düşürülmez.
            logger.LogWarning(ex, "ikas'ın il / ilçe kaydı okunamadı, adres yalnız adlarıyla gönderiliyor. Company={CompanyId}", companyId);
            return UnknownRegion;
        }
    }

    /// <summary>Siparişin yazılacağı satış kanalı: mağazanın seçtiği, bulunamazsa web sitesi.</summary>
    private IkasSalesChannel? FindChannel(IkasOrderSetup setup, string? sourceName)
    {
        if (!string.IsNullOrWhiteSpace(sourceName))
        {
            if (setup.Channels.FirstOrDefault(c => string.Equals(c.Name, sourceName.Trim(), StringComparison.OrdinalIgnoreCase)) is { } chosen)
                return chosen;
            logger.LogWarning("Seçilen sipariş kaynağı ikas'ta yok, web sitesi kanalı kullanılıyor: {SourceName}", sourceName);
        }

        return setup.Channels.FirstOrDefault(c => string.Equals(c.Type, IkasSalesChannel.StorefrontType, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Yöntemin mağazadaki karşılığı: satış kanalında açık olan, yoksa aynı türden tanımlı olan.</summary>
    private static IkasPaymentGateway? FindPaymentGateway(IkasOrderSetup setup, IkasSalesChannel channel, string methodCode)
    {
        if (!PaymentTypes.TryGetValue(methodCode, out var type))
            return null;

        var gateways = setup.PaymentGateways.Where(g => g.Type == type).ToList();
        return gateways.FirstOrDefault(g => channel.PaymentGatewayIds.Contains(g.Id)) ?? gateways.FirstOrDefault();
    }

    private async Task<IkasOrderSetup> GetSetupAsync(Guid companyId, CancellationToken cancellationToken)
        => cache.TryGetValue(SetupKey(companyId), out IkasOrderSetup? cached) && cached is not null
            ? cached
            : await ReadSetupAsync(companyId, cancellationToken);

    private async Task<IkasOrderSetup> ReadSetupAsync(Guid companyId, CancellationToken cancellationToken)
        => cache.Set(SetupKey(companyId), await ikasService.GetOrderSetupAsync(companyId, cancellationToken), SetupLifetime);

    private static string SetupKey(Guid companyId) => $"storefront-ikas-order-setup:{companyId:N}";

    private async Task<IkasCustomer?> ReadCustomerAsync(Guid companyId, string customerId, CancellationToken cancellationToken)
        => (await ReadCustomersAsync(companyId, new IkasCustomerQuery(CustomerId: customerId, Limit: 1), LookupTimeout, cancellationToken))
            .FirstOrDefault(c => c.Id == customerId);

    private async Task<List<IkasCustomer>> ReadCustomersAsync(Guid companyId, IkasCustomerQuery query, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limited.CancelAfter(timeout);
        return (await ikasService.GetCustomersAsync(companyId, query, limited.Token)).Customers;
    }

    private static bool IsActiveWithPhone(IkasCustomer customer, string mobilePhone)
        => !string.Equals(customer.AccountStatus, "DISABLED_ACCOUNT", StringComparison.OrdinalIgnoreCase)
            && StorefrontGatewayRules.IsSamePhone(customer.Phone, mobilePhone);

    private static List<StorefrontGatewaySavedAddress> ToSavedAddresses(IkasCustomer customer)
        => customer.Addresses
            .Where(a => !string.IsNullOrWhiteSpace(a.Id) && !string.IsNullOrWhiteSpace(a.AddressLine1)
                && !string.IsNullOrWhiteSpace(a.City?.Name) && !string.IsNullOrWhiteSpace(a.District?.Name)
                && StorefrontGatewayRules.IsDomestic(a.Country?.Name))
            .OrderByDescending(a => a.IsDefault == true)
            .Select(a => new StorefrontGatewaySavedAddress(
                a.Id!,
                a.Title,
                $"{a.FirstName} {a.LastName}".Trim(),
                a.Phone,
                a.City!.Name!,
                a.District!.Name!,
                $"{a.AddressLine1} {a.AddressLine2}".Trim(),
                a.PostalCode))
            .ToList();
}
