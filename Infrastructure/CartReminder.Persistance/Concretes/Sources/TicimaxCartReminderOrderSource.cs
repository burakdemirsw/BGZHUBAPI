using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using CartReminder.Application.DTOs;
using CartReminder.Application.Services;
using CartReminder.Domain.Constants;
using CartReminder.Persistance.Concretes.Services.Common;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using TicimaxOrderService;

namespace CartReminder.Persistance.Concretes.Sources;

/// <summary>
/// Ticimax'in "ödemesi bulunmayan siparişler"i. Müşteri kartla ödeme adımına geçince Ticimax siparişi ön sipariş (0) olarak açar;
/// ödeme gelmezse sipariş orada kalır. Ticimax saatleri Türkiye saatidir.
/// </summary>
public sealed class TicimaxCartReminderOrderSource(
    ITicimaxService ticimaxService,
    IMarketplaceCredentialProvider credentialProvider) : ICartReminderOrderSource
{
    /// <summary>Ticimax sipariş sayfasının üst sınırı.</summary>
    private const int PageSize = 100;

    /// <summary>Bir okumada en çok 5.000 sipariş; site sayfalamayı yok sayarsa sonsuz döngü olmasın.</summary>
    private const int MaxPages = 50;

    private const string SiteUrlSettingKey = "siteurl";

    /// <summary>
    /// Sonradan ödenen yöntemler (WebSiparisOdeme.OdemeTipi): 1 Havale, 2-3 Kapıda Ödeme, 7 Cari, 8 Mail Order, 10 Nakit, 12 Cari
    /// Kredi, 27 Mağazada Öde. Ödemesi beklenen bu siparişler yarım kalmış sayılmaz.
    /// </summary>
    private static readonly HashSet<int> OfflinePaymentTypes = [1, 2, 3, 7, 8, 10, 12, 27];

    private static readonly HashSet<int> ClosedStatuses =
    [
        (int)WebSiparisDurumlari.Iptal,
        (int)WebSiparisDurumlari.Iade,
        (int)WebSiparisDurumlari.Silinmis,
        (int)WebSiparisDurumlari.TeslimOncesiIptal,
        (int)WebSiparisDurumlari.IptalTalebi,
    ];

    /// <inheritdoc />
    public string ProviderCode => CartReminderCodes.SourceProviders.Ticimax;

    /// <inheritdoc />
    public bool HasOrderNumber => true;

    /// <inheritdoc />
    public bool CanSendByNumber => true;

    /// <inheritdoc />
    public async Task<IReadOnlyList<CartReminderSourceOrder>> GetUnpaidOrdersAsync(
        Guid companyId, DateTime startUtc, DateTime endUtc, CancellationToken cancellationToken = default)
    {
        var start = CartReminderTime.UtcToTurkey(startUtc);
        var end = CartReminderTime.UtcToTurkey(endUtc);

        // OdemeTamamlandi süzgecinin varsayılan değeri ödemesiz siparişleri gizleyebiliyor; iki okuma birleştirilir, ödeme durumu
        // siparişin kendisinden okunur.
        var orders = new Dictionary<int, WebSiparis>();
        foreach (var onlyIncomplete in new[] { true, false })
        {
            await foreach (var order in ReadOrdersAsync(
                companyId, new TicimaxOrderSearchQuery(start, end, IncludeItems: true, OnlyIncompletePayment: onlyIncomplete), cancellationToken))
                orders.TryAdd(order.ID, order);
        }

        return orders.Values
            .Where(o => o.SiparisTarihi >= start && o.SiparisTarihi <= end)
            .Select(Map)
            .OfType<CartReminderSourceOrder>()
            .Where(o => o.PaymentState == CartReminderPaymentState.Unpaid)
            .OrderByDescending(o => o.OrderDateUtc)
            .ToList();
    }

    /// <inheritdoc />
    public async Task<CartReminderSourceOrder?> GetOrderAsync(Guid companyId, string orderNumber, CancellationToken cancellationToken = default)
    {
        foreach (var onlyIncomplete in new[] { false, true })
        {
            var orders = await ticimaxService.SearchOrdersAsync(
                companyId,
                new TicimaxOrderSearchQuery(IncludeItems: true, OrderNumber: orderNumber, OnlyIncompletePayment: onlyIncomplete),
                cancellationToken);

            var order = orders.FirstOrDefault(o => string.Equals(o.SiparisNo?.Trim(), orderNumber, StringComparison.OrdinalIgnoreCase));
            if (order is not null)
                return Map(order);
        }

        return null;
    }

    /// <inheritdoc />
    public async Task<bool> HasLaterOrderAsync(Guid companyId, CartReminderSourceOrder order, CancellationToken cancellationToken = default)
    {
        if (ParseMemberId(order.CustomerCode) is not { } memberId)
            return false;

        var query = new TicimaxOrderSearchQuery(CartReminderTime.UtcToTurkey(order.OrderDateUtc), CustomerId: memberId, IncludeItems: true);
        await foreach (var other in ReadOrdersAsync(companyId, query, cancellationToken))
        {
            // Üye süzgeci sitede uygulanmazsa başkasının siparişi sayılmasın.
            if (other.UyeID == memberId
                && Map(other) is { PaymentState: CartReminderPaymentState.Paid or CartReminderPaymentState.OfflinePayment } later
                && later.OrderNumber != order.OrderNumber
                && later.OrderDateUtc > order.OrderDateUtc)
                return true;
        }

        return false;
    }

    /// <inheritdoc />
    public async Task<bool> HasSmsPermissionAsync(Guid companyId, CartReminderSourceOrder order, CancellationToken cancellationToken = default)
    {
        if (ParseMemberId(order.CustomerCode) is not { } memberId)
            return false;

        var members = await ticimaxService.GetCustomersAsync(companyId, new TicimaxCustomerQuery(CustomerId: memberId), cancellationToken);
        return members.Any(m => m.Id == memberId && m.HasSmsPermission);
    }

    /// <inheritdoc />
    public async Task<string?> GetSiteUrlAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var credentials = await credentialProvider.GetCredentialsAsync(companyId, ProviderCode, cancellationToken);
        var siteUrl = CartReminderText.TrimToNull(credentials.Get(SiteUrlSettingKey))?.TrimEnd('/');
        if (siteUrl is null)
            return null;

        return siteUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? siteUrl : $"https://{siteUrl}";
    }

    /// <summary>Sitedeki üye kimliği; üyesiz siparişte null.</summary>
    internal static int? ParseMemberId(string? customerCode)
        => int.TryParse(customerCode, NumberStyles.None, CultureInfo.InvariantCulture, out var memberId) && memberId > 0 ? memberId : null;

    private async IAsyncEnumerable<WebSiparis> ReadOrdersAsync(
        Guid companyId,
        TicimaxOrderSearchQuery query,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        for (var page = 1; page <= MaxPages; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var orders = await ticimaxService.SearchOrdersAsync(companyId, query with { Page = page, PageSize = PageSize }, cancellationToken);
            foreach (var order in orders)
                yield return order;

            if (orders.Count < PageSize)
                yield break;
        }
    }

    private static CartReminderSourceOrder? Map(WebSiparis order)
    {
        var orderNumber = CartReminderText.TrimToNull(order.SiparisNo);
        if (orderNumber is null || order.SiparisTarihi == default)
            return null;

        var delivery = order.TeslimatAdresi;
        var customerName = CartReminderText.TrimToNull(order.AdiSoyadi)
                           ?? CartReminderText.TrimToNull($"{order.UyeAdi} {order.UyeSoyadi}")
                           ?? CartReminderText.TrimToNull(delivery?.AliciAdi);

        return new CartReminderSourceOrder(
            orderNumber,
            CartReminderTime.TurkeyToUtc(order.SiparisTarihi),
            GetStatusName(order),
            GetPaymentState(order),
            order.UyeID > 0 ? order.UyeID.ToString(CultureInfo.InvariantCulture) : null,
            customerName,
            CartReminderText.TrimToNull(delivery?.AliciTelefon) ?? CartReminderText.TrimToNull(order.FaturaAdresi?.AliciTelefon),
            GetGrandTotal(order),
            CartReminderText.TrimToNull(order.ParaBirimi),
            CartReminderText.TrimToNull(order.OdemeLinki),
            DisplayNumber: orderNumber,
            CustomerEmail: CartReminderText.TrimToNull(order.Mail));
    }

    private static CartReminderPaymentState GetPaymentState(WebSiparis order)
    {
        if (order.IsMarketplace || ClosedStatuses.Contains(order.Durum))
            return CartReminderPaymentState.Closed;

        var payments = order.Odemeler ?? [];
        if (order.OdenenTutar > 0 || payments.Any(p => p.Onaylandi == (int)WebOdemeDurumlari.Onaylandi))
            return CartReminderPaymentState.Paid;

        if (payments.Any(p => p.Onaylandi == (int)WebOdemeDurumlari.OnayBekliyor && OfflinePaymentTypes.Contains(p.OdemeTipi)))
            return CartReminderPaymentState.OfflinePayment;

        // Ön sipariş ve "ödeme bekliyor" dışındaki durum: mağaza siparişi onaylamış, ödemesini kendisi çözmüştür.
        return order.Durum is (int)WebSiparisDurumlari.OnSiparis or (int)WebSiparisDurumlari.OdemeBekliyor
            ? CartReminderPaymentState.Unpaid
            : CartReminderPaymentState.Paid;
    }

    private static string? GetStatusName(WebSiparis order)
        => CartReminderText.TrimToNull(order.SiparisDurumu)
           ?? (TicimaxOrderStatusNames.All.TryGetValue((WebSiparisDurumlari)order.Durum, out var name) ? name : null);

    /// <summary>Ödenecek genel toplam; yazılmamışsa ürün + KDV + kargo (E-Ticaret SMS uyarlayıcısıyla aynı kural).</summary>
    private static decimal? GetGrandTotal(WebSiparis order)
    {
        var total = order.SiparisToplamTutari > 0
            ? order.SiparisToplamTutari
            : order.ToplamTutar + order.ToplamKdv + order.KargoTutari;
        return total > 0 ? Math.Round((decimal)total, 2, MidpointRounding.AwayFromZero) : null;
    }
}
