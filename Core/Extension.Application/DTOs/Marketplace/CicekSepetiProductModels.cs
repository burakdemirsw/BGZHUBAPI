using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Çiçeksepeti ürün listesi response modeli (GET /Products).
/// </summary>
[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class CicekSepetiProductListResponse
{
    [JsonPropertyName("totalCount")]
    public int? TotalCount { get; set; }

    [JsonPropertyName("products")]
    public List<CicekSepetiProduct> Products { get; set; } = [];
}

[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class CicekSepetiProduct
{
    [JsonPropertyName("productName")]
    public string? ProductName { get; set; }

    /// <summary>Ürünün Çiçeksepeti'ndeki "kc" ile başlayan kodu.</summary>
    [JsonPropertyName("productCode")]
    public string? ProductCode { get; set; }

    [JsonPropertyName("categoryId")]
    public long? CategoryId { get; set; }

    [JsonPropertyName("categoryName")]
    public string? CategoryName { get; set; }

    /// <summary>Tedarikçi varyant kodu; stok/fiyat güncellemesi bu kodla yapılır.</summary>
    [JsonPropertyName("stockCode")]
    public string? StockCode { get; set; }

    [JsonPropertyName("variantName")]
    public string? VariantName { get; set; }

    /// <summary>Tedarikçi ürün (model) kodu.</summary>
    [JsonPropertyName("mainProductCode")]
    public string? MainProductCode { get; set; }

    /// <summary>Doküman sayısal, örnek yanıt metin ("YAYINDA") gösterdiği için metin olarak tutulur.</summary>
    [JsonPropertyName("productStatusType")]
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? ProductStatusType { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("link")]
    public string? Link { get; set; }

    [JsonPropertyName("mediaLink")]
    public string? MediaLink { get; set; }

    /// <summary>1 Servis aracı, 2 Kargo, 3 Kargo + servis aracı.</summary>
    [JsonPropertyName("deliveryType")]
    public int? DeliveryType { get; set; }

    [JsonPropertyName("deliveryMessageType")]
    public int? DeliveryMessageType { get; set; }

    [JsonPropertyName("isUseStockQuantity")]
    [JsonConverter(typeof(FlexibleBooleanJsonConverter))]
    public bool? IsUseStockQuantity { get; set; }

    [JsonPropertyName("stockQuantity")]
    public int? StockQuantity { get; set; }

    /// <summary>Üstü çizili fiyat.</summary>
    [JsonPropertyName("listPrice")]
    public decimal? ListPrice { get; set; }

    [JsonPropertyName("salesPrice")]
    public decimal? SalesPrice { get; set; }

    [JsonPropertyName("barcode")]
    public string? Barcode { get; set; }

    [JsonPropertyName("isActive")]
    [JsonConverter(typeof(FlexibleBooleanJsonConverter))]
    public bool? IsActive { get; set; }

    [JsonPropertyName("passiveDescription")]
    public string? PassiveDescription { get; set; }

    [JsonPropertyName("images")]
    public List<string> Images { get; set; } = [];

    [JsonPropertyName("attributes")]
    public List<CicekSepetiProductAttribute> Attributes { get; set; } = [];

    [JsonPropertyName("operatorContacts")]
    public List<CicekSepetiOperatorContact> OperatorContacts { get; set; } = [];

    [JsonPropertyName("safetyInfo")]
    public CicekSepetiProductSafetyInfo? SafetyInfo { get; set; }
}

[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class CicekSepetiProductAttribute
{
    /// <summary>Özellik kodu (Kategori Özellik Listesi servisinden).</summary>
    [JsonPropertyName("id")]
    public long? Id { get; set; }

    [JsonPropertyName("valueId")]
    public long? ValueId { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("parentName")]
    public string? ParentName { get; set; }

    /// <summary>Kişiselleştirilebilir ürünlerde girilecek metnin karakter sayısı.</summary>
    [JsonPropertyName("textLength")]
    public int? TextLength { get; set; }
}

/// <summary>
/// İktisadi işletmeci bilgisi. Type: 1 İmalatçı, 2 İthalatçı, 3 Yetkili Temsilci, 4 İfa Hizmet Sağlayıcı.
/// </summary>
[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class CicekSepetiOperatorContact
{
    [JsonPropertyName("type")]
    public int? Type { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("address")]
    public string? Address { get; set; }

    [JsonPropertyName("email")]
    public string? Email { get; set; }
}

[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class CicekSepetiProductSafetyInfo
{
    [JsonPropertyName("warningDescription")]
    public string? WarningDescription { get; set; }

    [JsonPropertyName("ceSymbolValueId")]
    public long? CeSymbolValueId { get; set; }

    [JsonPropertyName("origin")]
    public string? Origin { get; set; }

    [JsonPropertyName("frontImage")]
    public string? FrontImage { get; set; }

    [JsonPropertyName("backImage")]
    public string? BackImage { get; set; }
}

/// <summary>
/// Stok ve fiyat güncelleme yanıtı; istek kuyruğa alınır, sonuç batchId ile sorgulanır.
/// </summary>
public sealed class CicekSepetiBatchResponse
{
    [JsonPropertyName("batchId")]
    public string? BatchId { get; set; }
}

/// <summary>
/// Ürün işlemleri kontrolü yanıtı (GET /Products/batch-status/{batchId}).
/// </summary>
[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class CicekSepetiBatchStatusResponse
{
    [JsonPropertyName("batchId")]
    public string? BatchId { get; set; }

    [JsonPropertyName("itemCount")]
    public int? ItemCount { get; set; }

    [JsonPropertyName("items")]
    public List<CicekSepetiBatchItem> Items { get; set; } = [];
}

public sealed class CicekSepetiBatchItem
{
    /// <summary>İşleme gönderilen kalem; işlem türüne (ürün yükleme, stok-fiyat) göre şekli değiştiği için ham tutulur.</summary>
    [JsonPropertyName("data")]
    public JsonElement? Data { get; set; }

    [JsonPropertyName("itemId")]
    public string? ItemId { get; set; }

    /// <summary>Pending, Processing, Success, Failed, Warning.</summary>
    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("failureReasons")]
    public List<CicekSepetiFailureReason> FailureReasons { get; set; } = [];

    [JsonPropertyName("lastModificationDate")]
    public string? LastModificationDate { get; set; }
}

[JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
public sealed class CicekSepetiFailureReason
{
    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("code")]
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? Code { get; set; }
}
