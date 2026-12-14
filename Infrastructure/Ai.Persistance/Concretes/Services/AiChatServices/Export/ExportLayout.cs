using System;
using System.Collections.Generic;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Export;

/// <param name="FallbackFor">Bu başlıktaki kolon doluysa yazılmaz (ör. satır tutarı varken sipariş toplamı).</param>
internal sealed record ExportColumn(string Header, ExportValueKind Kind, Func<ExportRow, object?> Read, string? FallbackFor = null)
{
    internal static ExportColumn Text(string header, params string[] paths) => new(header, ExportValueKind.Text, row => row.Text(paths));

    /// <summary>Durum kodunu Türkçe adıyla yazar.</summary>
    internal static ExportColumn Status(string header, params string[] paths)
        => new(header, ExportValueKind.Text, row => row.Text(paths) is { } status ? MarketplaceStatusLabels.Resolve(status) : null);

    /// <summary>Durumu sayı olarak dönen sağlayıcıda (ikas) sayı, <typeparamref name="TStatus"/> değeridir.</summary>
    internal static ExportColumn Status<TStatus>(string header, params string[] paths) where TStatus : struct, Enum
        => new(header, ExportValueKind.Text, row => row.Text(paths) is { } status
            ? MarketplaceStatusLabels.Resolve(Enum.TryParse<TStatus>(status, out var value) && Enum.IsDefined(value) ? value.ToString() : status)
            : null);

    internal static ExportColumn Number(string header, params string[] paths) => new(header, ExportValueKind.Number, row => row.Number(paths));

    internal static ExportColumn Money(string header, params string[] paths) => new(header, ExportValueKind.Money, row => row.Number(paths));

    internal static ExportColumn Date(string header, params string[] paths) => new(header, ExportValueKind.Date, row => row.Date(paths));
}

/// <summary>
/// Liste türünün Excel düzeni: kaydın alt satır listesi ve kolonlar. Sağlayıcılar aynı bilgiyi farklı adlarla
/// döndürdüğünden kolon, bilinen adların hepsini sırayla dener; hiçbir satırda dolmayan kolon yazılmaz.
/// </summary>
/// <param name="LineLists">Alt satır listesinin olası adları; ilk bulunan açılır.</param>
/// <param name="KeyHeaders">Bunlardan biri bile dolmadıysa yanıt tanınmıyordur; liste genel düzenle yazılır.</param>
internal sealed record ExportLayout(
    IReadOnlyList<string> LineLists,
    IReadOnlyList<string> KeyHeaders,
    IReadOnlyList<ExportColumn> Columns)
{
    private const string OrderNumberHeader = "Sipariş No";
    private const string ProductHeader = "Ürün";
    private const string BarcodeHeader = "Barkod";
    private const string StockCodeHeader = "Stok Kodu";
    private const string CustomerHeader = "Müşteri";
    private const string AmountHeader = "Tutar";
    private const string QuestionHeader = "Soru";

    private static readonly string[] QuantityPaths = ["line:quantity", "line:productQuantity"];

    // İndirimli (müşterinin ödediği) birim fiyat önce gelir.
    private static readonly string[] UnitPricePaths =
        ["line:lineUnitPrice", "line:unitPrice", "line:finalPrice", "line:itemPrice", "line:price", "line:productPrice"];

    private static readonly string[] CustomerPaths =
    [
        "customerName", "customerFullName", "customerFirstName+customerLastName+customerSurname", "customer.fullName",
        "customer.name", "customer.firstName+customer.lastName", "customerContactName", "buyerName", "receiverName",
        "shippingAddress.fullName"
    ];

    private static readonly string[] CargoCompanyPaths =
    [
        "cargoProviderName", "cargoCompany", "shipmentProvider", "shipmentCompany", "shippingCompanyName",
        "orderPackages[0].trackingInfo.cargoCompany"
    ];

    private static readonly string[] CargoTrackingPaths =
    [
        "cargoTrackingNumber", "trackingNumber", "shipmentTrackingNumber", "cargoNumber", "shipmentNumber",
        "shippingTrackingCode", "orderPackages[0].trackingInfo.trackingNumber"
    ];

    private static readonly ExportLayout Orders = new(
        ["lines", "shipmentLines", "orderLineItems", "lineItems", "orderItems", "orderDetails", "items", "products"],
        [OrderNumberHeader],
        [
            ExportColumn.Text(OrderNumberHeader, "orderNumber", "orderNo", "orderId", "name", "id"),
            ExportColumn.Text("Paket No", "packageNumber", "shipmentPackageId"),

            // Trendyol ve Boyner sipariş tarihini Türkiye saatinin milisaniye karşılığı olarak verir.
            new("Sipariş Tarihi", ExportValueKind.Date, row => row.LocalDate("orderDate")
                ?? row.Date("orderedAt", "orderCreateDate+orderCreateTime", "createdAt", "createdDate", "packageHistories[status=Created].createdDate")),
            ExportColumn.Status<OrderStatusEnum>("Durum", "statusLabel", "status", "shipmentPackageStatus", "orderProductStatus", "orderStatus", "shipmentStatus", "state"),
            ExportColumn.Status("Kargo Durumu", "orderPackageStatus", "fulfillmentStatus", "packagingStatus"),
            ExportColumn.Status<OrderPaymentStatusEnum>("Ödeme Durumu", "orderPaymentStatus", "financialStatus", "paymentStatus"),
            ExportColumn.Date("Faturalanma Tarihi", "packageHistories[status=Invoiced].createdDate"),
            ExportColumn.Date("İptal Tarihi", "cancelledAt", "canceledDateTime"),
            new(OrderShippingDeadline.DateHeader, ExportValueKind.Date, OrderShippingDeadline.ReadDate),
            new(OrderShippingDeadline.DelayHeader, ExportValueKind.Number, OrderShippingDeadline.ReadDelay),
            ExportColumn.Text(CustomerHeader, CustomerPaths),
            ExportColumn.Text(ProductHeader, "line:productName", "line:variant.name", "line:product.name", "line:name", "line:title"),
            ExportColumn.Text(StockCodeHeader,
                "line:stockCode", "line:merchantSku", "line:variant.sku", "line:product.stockCode", "line:productSku", "line:sku", "line:productCode", "line:code"),
            ExportColumn.Text(BarcodeHeader, "line:barcode", "line:variant.barcodeList", "line:product.barcode", "line:productBarcode"),
            ExportColumn.Text("Renk", "line:productColor", "line:product.color"),
            ExportColumn.Text("Beden", "line:productSize", "line:product.size.name"),
            ExportColumn.Number("Adet", QuantityPaths),
            ExportColumn.Money("Birim Fiyat", UnitPricePaths),
            new(AmountHeader, ExportValueKind.Money, ReadLineTotal),
            new("Sipariş Toplamı", ExportValueKind.Money,
                row => row.IsFirstLine ? row.Number("packageTotalPrice", "totalPrice", "totalFinalPrice", "totalAmount", "total", "finalAmount") : null,
                FallbackFor: AmountHeader),
            ExportColumn.Text("Para Birimi", "line:currencyCode", "currencyCode", "currency"),
            ExportColumn.Text("Kargo Firması", CargoCompanyPaths),
            ExportColumn.Text("Kargo Takip No", CargoTrackingPaths)
        ]);

    private static readonly ExportLayout Products = new(
        ["variants", "stocks", "locations"],
        [ProductHeader, BarcodeHeader, StockCodeHeader],
        [
            ExportColumn.Text(ProductHeader, "productName", "title", "name", "productTitle"),
            ExportColumn.Text("Varyant", "sub:attributes", "sub:variantValues", "sub:title", "variantAttributes", "variantName", "variantTitle"),
            ExportColumn.Text("Marka", "brand.name", "brand", "vendor"),
            ExportColumn.Text("Kategori", "category.name", "category", "categoryName", "mainCategory", "categories"),
            ExportColumn.Text("Model Kodu", "productMainId", "modelCode", "mainProductCode"),
            ExportColumn.Text(StockCodeHeader, "line:stockCode", "line:merchantSku", "line:sku", "line:productCode", "stockCode", "merchantSku", "sku", "productCode"),
            ExportColumn.Text(BarcodeHeader, "line:barcode", "line:barcodes", "barcode", "barcodes"),
            ExportColumn.Text("Renk", "color"),
            ExportColumn.Text("Beden", "size"),
            ExportColumn.Text("Depo", "sub:stockLocationName", "sub:locationName"),
            ExportColumn.Number("Stok",
                "line:quantity", "line:stockQuantity", "line:availableStock", "sub:stockCount", "sub:available", "line:stock",
                "line:inventoryQuantity", "line:totalStock", "totalStock", "totalAvailable", "totalInventory"),
            ExportColumn.Number("Fiziksel Stok", "sub:onHand"),
            ExportColumn.Number("Siparişe Ayrılan", "sub:committed"),
            ExportColumn.Money("Satış Fiyatı", "line:salePrice", "line:salesPrice", "line:sellPrice", "line:price", "price", "minPrice"),
            ExportColumn.Money("En Yüksek Fiyat", "maxPrice"),
            ExportColumn.Money("İndirimli Fiyat", "line:discountedPrice", "line:discountPrice"),
            ExportColumn.Money("Liste Fiyatı", "line:listPrice", "line:compareAtPrice", "line:marketPrice"),
            ExportColumn.Text("Para Birimi", "line:currency", "currency", "currencyType"),
            ExportColumn.Number("KDV %", "line:vatRate"),
            ExportColumn.Number("Komisyon %", "line:commission", "line:commissionRate"),
            ExportColumn.Text("Satışta", "line:isOnSale", "line:isSalable", "line:isActive", "isActive"),
            ExportColumn.Text("Kilitli", "line:isLocked"),
            ExportColumn.Text("Kilit Nedeni", "line:lockReason"),
            ExportColumn.Status("Durum", "status", "saleStatus", "productStatusType"),
            ExportColumn.Date("Oluşturma Tarihi", "line:createdDate", "createdDate", "createdAt"),
            ExportColumn.Date("Güncelleme Tarihi", "lastModifiedDate", "lastUpdateDate", "updatedDate", "updatedAt"),
            ExportColumn.Text("Ürün Linki", "line:productUrl", "url", "link")
        ]);

    private static readonly ExportLayout Claims = new(
        ["items", "orderItems"],
        [OrderNumberHeader, ProductHeader],
        [
            ExportColumn.Text("İade No", "claimReturnId"),
            ExportColumn.Text(OrderNumberHeader, "orderNumber", "orderId"),
            new("Sipariş Tarihi", ExportValueKind.Date, row => row.LocalDate("orderDate")),
            ExportColumn.Date("İade Tarihi", "claimDate", "requestDate", "createdAt", "createdDate"),
            ExportColumn.Status("Durum", "line:claimItems[0].claimItemStatus.name", "status", "orderItemCancelStatus", "line:status"),
            ExportColumn.Text("İade Nedeni",
                "line:claimItems[0].customerClaimItemReason.name", "returnReasonDescription", "returnReasonType", "cancelReason", "line:claimReason", "line:reason"),
            ExportColumn.Text("Müşteri Notu", "line:claimItems[0].customerNote", "line:customerNote"),
            ExportColumn.Text(CustomerHeader, CustomerPaths),
            ExportColumn.Text(ProductHeader, "line:orderLine.productName", "line:productName", "line:name"),
            ExportColumn.Text(StockCodeHeader, "line:orderLine.merchantSku", "line:merchantSku", "line:supplierProductCode", "line:productCode"),
            ExportColumn.Text(BarcodeHeader, "line:orderLine.barcode", "line:barcode"),
            ExportColumn.Text("Renk", "line:orderLine.productColor"),
            ExportColumn.Text("Beden", "line:orderLine.productSize"),
            new("Adet", ExportValueKind.Number, row => row.Count("line:claimItems") ?? row.Number(QuantityPaths)),
            ExportColumn.Money("Birim Fiyat", "line:orderLine.price", "line:unitPrice", "line:price"),
            ExportColumn.Text("Kargo Firması", CargoCompanyPaths),
            ExportColumn.Text("Kargo Takip No", CargoTrackingPaths)
        ]);

    private static readonly ExportLayout Questions = new(
        [],
        [QuestionHeader],
        [
            ExportColumn.Date("Soru Tarihi", "creationDate", "questionDate", "createdAt", "createdDate", "createDate"),
            ExportColumn.Text(OrderNumberHeader, "orderNumber"),
            ExportColumn.Text("Konu", "questionSubject", "subject.description", "subject.name", "subject"),
            ExportColumn.Text(QuestionHeader, "text", "question", "questionText", "lastContent", "content"),
            ExportColumn.Text("Cevap", "answer.text", "answer", "answerText", "answers[0].answer", "answers[0].text", "answers[0].content"),
            ExportColumn.Date("Cevap Tarihi", "answer.creationDate", "answerDate", "answeredDate", "answeredAt", "answers[0].createdAt"),
            new("Durum", ExportValueKind.Text, ReadQuestionStatus),
            ExportColumn.Text(CustomerHeader, ["userName", .. CustomerPaths, "fullName"]),
            ExportColumn.Text(ProductHeader, "productName", "productTitle", "product.name", "product.productName"),
            ExportColumn.Text("Model Kodu", "productMainId", "modelCode"),
            ExportColumn.Text(StockCodeHeader, "merchantSku", "product.stockCode", "product.merchantSku", "product.code", "product.sku"),
            ExportColumn.Text(BarcodeHeader, "barcode", "product.barcode"),
            ExportColumn.Text("Ürün Linki", "webUrl", "productUrl", "product.url")
        ]);

    private static readonly ExportLayout Customers = new(
        [],
        [CustomerHeader, "E-posta", "Telefon"],
        [
            ExportColumn.Text(CustomerHeader, "fullName", "firstName+lastName+surname", "name"),
            ExportColumn.Text("Müşteri Kodu", "customerCode"),
            ExportColumn.Text("E-posta", "email"),
            ExportColumn.Text("Telefon", "phone", "mobilePhone", "mobilePhoneNumber", "phoneNumber"),
            ExportColumn.Number("Sipariş Adedi", "orderCount"),
            ExportColumn.Money("Toplam Tutar", "totalAmount", "totalSpent", "totalOrderPrice"),
            ExportColumn.Text("Para Birimi", "currency"),
            ExportColumn.Text("Şehir", "city.name", "city", "addresses[0].city"),
            ExportColumn.Text("İlçe", "district.name", "district", "addresses[0].district"),
            ExportColumn.Date("İlk Sipariş", "firstOrderDate"),
            ExportColumn.Date("Son Sipariş", "lastOrderDate"),
            ExportColumn.Date("Kayıt Tarihi", "registrationDate", "createdDate", "createdAt"),
            ExportColumn.Date("Son Giriş", "lastLoginDate"),
            ExportColumn.Number("Para Puan", "loyaltyPoints"),
            ExportColumn.Text("Sipariş Numaraları", "orderNumbers")
        ]);

    private static readonly Dictionary<MarketplaceListKind, ExportLayout> Layouts = new()
    {
        [MarketplaceListKind.Orders] = Orders,
        [MarketplaceListKind.Products] = Products,
        [MarketplaceListKind.Claims] = Claims,
        [MarketplaceListKind.Questions] = Questions,
        [MarketplaceListKind.Customers] = Customers
    };

    internal static ExportLayout? Find(MarketplaceListKind kind) => Layouts.GetValueOrDefault(kind);

    /// <summary>Durum kodu yerine yalnız cevaplanıp cevaplanmadığını bildiren sağlayıcılar vardır.</summary>
    private static object? ReadQuestionStatus(ExportRow row)
        => (row.Text("status") ?? row.Text("answered")) switch
        {
            null => null,
            ExportValueReader.TrueText => MarketplaceStatusLabels.Resolve("Answered"),
            ExportValueReader.FalseText => MarketplaceStatusLabels.Resolve("Unanswered"),
            var status => MarketplaceStatusLabels.Resolve(status)
        };

    /// <summary>Sağlayıcı satır toplamını vermiyorsa birim fiyat × adettir.</summary>
    private static object? ReadLineTotal(ExportRow row)
        => row.Number("line:lineTotal", "line:discountedTotalPrice", "line:totalPrice") ?? row.Number(UnitPricePaths) * row.Number(QuantityPaths);
}
