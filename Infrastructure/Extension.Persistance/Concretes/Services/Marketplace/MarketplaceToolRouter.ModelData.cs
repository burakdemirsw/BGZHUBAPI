using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Extension.Application.DTOs.Marketplace;
using Extension.Persistance.Concretes.Services.Website;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// Modele giden kısa kayıtlar (<see cref="MarketplaceToolResult.ModelDataJson"/>). Ham kayıt derin ya da çok alanlı olunca genel
/// önizleme asıl bilgiyi keser: ürünün beden / renk özellikleri dördüncü seviyede kalır, ikas siparişinin müşterisi ve ürün
/// satırları ilk 20 alandan sonra gelir. Burada kayıt düzleştirilir; ekrandaki kart ve tablo ham kayıttan çizilmeye devam eder.
/// </summary>
public partial class MarketplaceToolRouter
{
    // Kayıt başına modele giden en çok varyasyon / sipariş satırı; tam sayı VariantCount / LineCount'tadır.
    private const int ModelMaxVariants = 100;
    private const int ModelMaxOrderLines = 100;

    private static string SerializeModelData(object data) => JsonSerializer.Serialize(data, TicimaxModelJsonOptions);

    private static List<TicimaxModelProduct> ToTicimaxProductModel(List<TicimaxProductResponse> products)
        => products.Select(product => new TicimaxModelProduct(
            product.Id,
            NullIfBlank(product.Name),
            NullIfBlank(product.Brand),
            NullIfBlank(product.MainCategory),
            product.IsActive ? null : false,
            product.TotalStock,
            product.Variants.Select(variant => NullIfBlank(variant.Currency)).FirstOrDefault(currency => currency is not null),
            product.Variants.Count,
            product.Variants.Take(ModelMaxVariants).Select(variant => new ModelVariant(
                JoinTicimaxOptions(variant.Attributes),
                NullIfBlank(variant.StockCode),
                JoinCodes([variant.Barcode, .. variant.Barcodes]),
                (decimal)variant.StockQuantity,
                (decimal)variant.SalePrice,
                variant.DiscountedPrice > 0 ? (decimal)variant.DiscountedPrice : null,
                IsActive: variant.IsActive ? null : false,
                PriceExcludesVat: variant.IsVatIncluded ? null : true,
                VatRate: variant.IsVatIncluded ? null : variant.VatRate)).ToList(),
            NullIfBlank(product.Url))).ToList();

    private static List<TicimaxModelProduct> ToTicimaxStockModel(List<TicimaxProductStockResponse> products)
        => products.Select(product => new TicimaxModelProduct(
            product.ProductCardId,
            NullIfBlank(product.ProductName),
            NullIfBlank(product.Brand),
            null,
            product.IsActive ? null : false,
            product.TotalStock,
            product.Variants.Select(variant => NullIfBlank(variant.Currency)).FirstOrDefault(currency => currency is not null),
            product.Variants.Count,
            product.Variants.Take(ModelMaxVariants).Select(variant => new ModelVariant(
                JoinTicimaxOptions(variant.Attributes),
                NullIfBlank(variant.ProductCode),
                NullIfBlank(variant.Barcode),
                (decimal)variant.StockQuantity,
                (decimal)variant.SalePrice,
                variant.DiscountedPrice > 0 ? (decimal)variant.DiscountedPrice : null,
                IsMatched: variant.IsMatched ? true : null,
                IsActive: variant.IsActive ? null : false)).ToList(),
            null)).ToList();

    private static List<IkasModelProduct> ToIkasProductModel(List<IkasProductDetailResponse> products)
        => products.Select(product => new IkasModelProduct(
            product.Id,
            product.Name,
            NullIfBlank(product.Brand),
            JoinCodes(product.Categories),
            JoinCodes(product.Tags),
            product.TotalStock,
            product.Variants.Select(variant => NullIfBlank(variant.Currency)).FirstOrDefault(currency => currency is not null),
            product.CreatedAt?.ToLocalTime(),
            product.Variants.Count,
            product.Variants.Take(ModelMaxVariants).Select(variant => new ModelVariant(
                JoinOptions(variant.VariantValues.Select(value => (value.Name, value.Value))),
                NullIfBlank(variant.Sku),
                JoinCodes(variant.Barcodes),
                variant.TotalStock,
                variant.SellPrice,
                variant.DiscountPrice is > 0 ? variant.DiscountPrice : null,
                BuyPrice: variant.BuyPrice is > 0 ? variant.BuyPrice : null,
                StockByLocation: variant.Stocks.Count > 1
                    ? string.Join(", ", variant.Stocks.Select(stock => $"{stock.StockLocationName ?? "Depo"}: {stock.StockCount.ToString(CultureInfo.InvariantCulture)}"))
                    : null,
                IsActive: variant.IsActive ? null : false,
                SellsWhenOutOfStock: variant.SellIfOutOfStock ? true : null)).ToList())).ToList();

    private static List<IkasModelOrder> ToIkasOrderModel(List<IkasOrder> orders, IkasOrderTagNames? tags)
        => orders.Select(order => ToIkasOrderModel(order, tags)).ToList();

    private static IkasModelOrder ToIkasOrderModel(IkasOrder order, IkasOrderTagNames? tags)
    {
        var total = order.TotalFinalPrice ?? order.TotalPrice;
        var shippingLines = order.ShippingLines ?? [];
        var shippingAddress = FormatIkasAddress(order.ShippingAddress);
        var lines = order.OrderLineItems ?? [];

        return new IkasModelOrder(
            order.Id,
            order.OrderNumber,
            FromIkasTime(order.OrderedAt),
            order.Status.ToString(),
            NullIfBlank(order.OrderPackageStatus),
            order.OrderPaymentStatus?.ToString(),
            total,
            IfDifferent(order.NetTotalFinalPrice, total),
            IfDifferent(order.TotalPrice, total),
            shippingLines.Count == 0 ? null : shippingLines.Sum(line => line.FinalPrice),
            SumOrNull(order.TaxLines?.Select(line => line.Price)),
            NullIfBlank(order.CurrencyCode),
            NullIfBlank(order.CouponCode),
            order.OrderAdjustments is not { Count: > 0 } adjustments ? null : adjustments.Select(adjustment => new IkasModelAdjustment(
                NullIfBlank(adjustment.Name),
                NullIfBlank(adjustment.Type),
                adjustment.Amount,
                NullIfBlank(adjustment.AmountType))).ToList(),
            SumOrNull(order.GiftCardLines?.Select(line => line.Amount)),
            SumOrNull(order.LoyaltyLines?.Select(line => line.Amount)),
            NullIfBlank(order.SalesChannel?.Name),
            NullIfBlank(order.Storefront?.Name),
            NullIfBlank(order.StockLocation?.Name),
            NullIfBlank(order.Branch?.Name),
            NullIfBlank($"{order.Staff?.FirstName} {order.Staff?.LastName}"),
            NullIfBlank(order.CreatedBy),
            NullIfBlank(order.Customer?.FullName) ?? NullIfBlank($"{order.Customer?.FirstName} {order.Customer?.LastName}"),
            NullIfBlank(order.Customer?.Email),
            NullIfBlank(order.Customer?.Phone) ?? NullIfBlank(order.ShippingAddress?.Phone),
            order.CustomerOrderCount,
            order.Customer?.IsGuestCheckout == true ? true : null,
            JoinCodes((order.CustomerGroups ?? []).Select(group => group.Name)),
            JoinCodes((order.CustomerSegments ?? []).Select(segment => segment.Name)),
            order.ShippingMethod?.ToString(),
            shippingAddress,
            ToIkasBilling(order.BillingAddress, shippingAddress),
            NullIfBlank(order.Note),
            order.IsGiftPackage == true ? true : null,
            NullIfBlank(order.GiftPackageNote),
            NullIfBlank(order.CancelReason),
            FromIkasTime(order.CancelledAt),
            FromIkasTime(order.PaidAt),
            FromIkasTime(order.DeliveredAt),
            JoinCodes((order.PaymentMethods ?? []).Select(method => method.PaymentGatewayName ?? method.Type.ToString())),
            order.OrderPackages is not { Count: > 0 } packages ? null : packages.Select(package => new IkasModelPackage(
                NullIfBlank(package.OrderPackageNumber),
                package.OrderPackageFulfillStatus?.ToString(),
                NullIfBlank(package.TrackingInfo?.CargoCompany),
                NullIfBlank(package.TrackingInfo?.TrackingNumber),
                NullIfBlank(package.TrackingInfo?.TrackingLink),
                NullIfBlank(package.Note),
                NullIfBlank(package.ErrorMessage),
                NullIfBlank(package.RefundSource))).ToList(),
            IkasOrderStates.IsInvoiced(order),
            !IkasOrderStates.IsInvoiced(order) ? null : order.Invoices.Select(invoice => new IkasModelInvoice(
                NullIfBlank(invoice.InvoiceNumber),
                NullIfBlank(invoice.AppName),
                FromIkasTime(invoice.CreatedAt))).ToList(),
            tags?.NamesOf(order.OrderTagIds) is { Count: > 0 } tagNames ? string.Join(", ", tagNames) : null,
            order.ItemCount,
            lines.Count,
            lines.Take(ModelMaxOrderLines).Select(line => new IkasModelOrderLine(
                NullIfBlank(line.Variant?.Name),
                JoinOptions((line.Variant?.VariantValues ?? []).Select(value => (value.VariantTypeName, value.VariantValueName))),
                NullIfBlank(line.Variant?.Sku),
                JoinCodes(line.Variant?.BarcodeList ?? []),
                line.Quantity,
                line.FinalPrice ?? line.Price,
                line.Status?.ToString(),
                FromIkasTime(line.StatusUpdatedAt),
                NullIfBlank(line.Variant?.Brand?.Name),
                (line.Variant?.Prices ?? []).Select(price => price.BuyPrice).FirstOrDefault(price => price is > 0),
                line.Discount is not { Amount: > 0 } discount ? null
                    : new IkasModelDiscount(discount.Amount, NullIfBlank(discount.AmountType), NullIfBlank(discount.Reason)),
                JoinOptions((line.Options ?? []).Select(option => (option.Name,
                    JoinCodes((option.Values ?? []).Select(value => value.Value)))))))
                .ToList());
    }

    /// <summary>Fatura bilgisi: adres teslimat adresiyle aynıysa yazılmaz, firma / vergi bilgisi yine yazılır.</summary>
    private static IkasModelBilling? ToIkasBilling(IkasOrderAddress? address, string? shippingAddress)
    {
        if (address is null)
            return null;

        var formatted = FormatIkasAddress(address);
        var billing = new IkasModelBilling(
            NullIfBlank($"{address.FirstName} {address.LastName}"),
            NullIfBlank(address.Company),
            string.Equals(formatted, shippingAddress, StringComparison.OrdinalIgnoreCase) ? null : formatted,
            NullIfBlank(address.TaxOffice),
            NullIfBlank(address.TaxNumber));

        return billing is { Company: null, Address: null, TaxOffice: null, TaxNumber: null } ? null : billing;
    }

    private static decimal? IfDifferent(decimal? value, decimal? reference)
        => value is { } amount && (reference is null || Math.Abs(amount - reference.Value) >= 0.01m) ? amount : null;

    private static decimal? SumOrNull(IEnumerable<decimal>? amounts)
        => amounts?.ToList() is { Count: > 0 } list && list.Sum() is var sum && sum != 0 ? sum : null;

    // Ticimax özelliğin türünü (Renk, Beden) Type'ta verir; adı her zaman türü söylemez.
    private static string? JoinTicimaxOptions(IEnumerable<TicimaxVariantAttributeResponse> attributes)
        => JoinOptions(attributes.Select(attribute => (NullIfBlank(attribute.Type) ?? attribute.Name, attribute.Value)));

    /// <summary>"Renk: Siyah, Beden: M"; değeri olmayan özellik yazılmaz, hiç yoksa <c>null</c>.</summary>
    private static string? JoinOptions(IEnumerable<(string? Name, string? Value)> options)
    {
        var parts = options
            .Where(option => !string.IsNullOrWhiteSpace(option.Value))
            .Select(option => NullIfBlank(option.Name) is { } name ? $"{name}: {option.Value!.Trim()}" : option.Value!.Trim())
            .ToList();
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    private static string? JoinCodes(IEnumerable<string?> codes)
    {
        var distinct = codes.Select(NullIfBlank).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return distinct.Count == 0 ? null : string.Join(", ", distinct);
    }

    private static string? FormatIkasAddress(IkasOrderAddress? address)
    {
        if (address is null)
            return null;

        var parts = new[] { address.AddressLine1, address.AddressLine2, address.District?.Name, address.City?.Name }
            .Select(NullIfBlank).OfType<string>().ToList();
        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    /// <param name="Options">Varyasyonun özellikleri, ör. "Renk: Siyah, Beden: M".</param>
    /// <param name="IsMatched">Aranan barkod / koda uyan varyasyon; diğerleri alternatif beden / renktir.</param>
    /// <param name="StockByLocation">Birden çok depo varsa depo başına stok.</param>
    private sealed record ModelVariant(
        string? Options,
        string? Code,
        string? Barcode,
        decimal Stock,
        decimal? Price,
        decimal? DiscountedPrice,
        decimal? BuyPrice = null,
        string? StockByLocation = null,
        bool? IsMatched = null,
        bool? IsActive = null,
        bool? SellsWhenOutOfStock = null,
        bool? PriceExcludesVat = null,
        double? VatRate = null);

    private sealed record TicimaxModelProduct(
        int ProductCardId,
        string? Name,
        string? Brand,
        string? Category,
        bool? IsActive,
        double TotalStock,
        string? Currency,
        int VariantCount,
        List<ModelVariant> Variants,
        string? Url);

    private sealed record IkasModelProduct(
        string ProductId,
        string? Name,
        string? Brand,
        string? Categories,
        string? Tags,
        decimal TotalStock,
        string? Currency,
        DateTime? CreatedDate,
        int VariantCount,
        List<ModelVariant> Variants);

    // NetTotal: İadeler ve sonradan eklenen ürünler yansıtılmış toplam; Total'dan farklıysa yazılır.
    // SubTotal: Ürünlerin indirimsiz toplamı; Total'dan farklıysa yazılır.
    // CreatedBy: CUSTOMER (müşteri), ADMIN (mağaza panelden), UPSELL.
    // Billing: Fatura bilgisi; yoksa fatura adresi teslimat adresidir.
    private sealed record IkasModelOrder(
        string OrderId,
        string OrderNumber,
        DateTime? OrderDate,
        string Status,
        string? PackageStatus,
        string? PaymentStatus,
        decimal? Total,
        decimal? NetTotal,
        decimal? SubTotal,
        decimal? ShippingFee,
        decimal? TaxTotal,
        string? Currency,
        string? CouponCode,
        List<IkasModelAdjustment>? Adjustments,
        decimal? GiftCardTotal,
        decimal? LoyaltyTotal,
        string? SalesChannel,
        string? Storefront,
        string? StockLocation,
        string? Branch,
        string? Staff,
        string? CreatedBy,
        string? CustomerName,
        string? CustomerEmail,
        string? CustomerPhone,
        double? CustomerOrderCount,
        bool? IsGuestCheckout,
        string? CustomerGroups,
        string? CustomerSegments,
        string? ShippingMethod,
        string? ShippingAddress,
        IkasModelBilling? Billing,
        string? Note,
        bool? IsGiftPackage,
        string? GiftPackageNote,
        string? CancelReason,
        DateTime? CancelledDate,
        DateTime? PaidDate,
        DateTime? DeliveredDate,
        string? PaymentMethods,
        List<IkasModelPackage>? Packages,
        bool IsInvoiced,
        List<IkasModelInvoice>? Invoices,
        string? Tags,
        double? ItemCount,
        int LineCount,
        List<IkasModelOrderLine> Lines);

    // Type: DECREMENT indirim, INCREMENT ek ücret.
    // AmountType: AMOUNT tutar, RATIO yüzde.
    private sealed record IkasModelAdjustment(string? Name, string? Type, decimal Amount, string? AmountType);

    private sealed record IkasModelBilling(string? Name, string? Company, string? Address, string? TaxOffice, string? TaxNumber);

    // Error: Kargo uygulamasının hata mesajı.
    // RefundSource: İade paketini açan: MERCHANT (mağaza), APP, AUTO_CANCEL (iptal talebi kendiliğinden onaylandı), FIRSAT.
    private sealed record IkasModelPackage(
        string? PackageNumber,
        string? Status,
        string? CargoCompany,
        string? TrackingNumber,
        string? TrackingLink,
        string? Note,
        string? Error,
        string? RefundSource);

    // ikas'ta siparişe eklenmiş fatura: faturayı kesen uygulama (e-fatura entegratörü) siparişe yazar. ikas'ın fatura tipi
    // (type) modele verilmez: gerçek mağazada bireysel müşterinin faturası da COMPANY geliyor, müşteri tipini söylemiyor.
    private sealed record IkasModelInvoice(string? InvoiceNumber, string? AppName, DateTime? CreatedDate);

    // StatusDate: Satır durumunun son değiştiği an (iptal / iade / teslim).
    // BuyPrice: Sipariş anındaki alış fiyatı (kâr hesabı için).
    // CustomOptions: Müşterinin seçtiği ürün seçenekleri (isim yazdırma vb.).
    private sealed record IkasModelOrderLine(
        string? ProductName,
        string? Options,
        string? Sku,
        string? Barcode,
        int Quantity,
        decimal? UnitPrice,
        string? Status,
        DateTime? StatusDate,
        string? Brand,
        decimal? BuyPrice,
        IkasModelDiscount? Discount,
        string? CustomOptions);

    // AmountType: AMOUNT tutar, RATIO yüzde.
    private sealed record IkasModelDiscount(decimal Amount, string? AmountType, string? Reason);
}
