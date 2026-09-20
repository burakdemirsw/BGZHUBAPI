using System;
using System.Text.Json.Serialization;
using Extension.Application.DTOs.Marketplace;

namespace Extension.Application.DTOs.InvoiceIntegrator;

// ══════════════════════════════════════════════════════════════
// Sorgu / işlem istekleri
// ══════════════════════════════════════════════════════════════

/// <summary>
/// GET /api/invoice/taxpayers/{taxId}: VKN/TCKN'nin e-fatura mükellefi olup olmadığını ve etiketlerini sorgular.
/// </summary>
public sealed record TrendyolEFaturamTaxPayerQuery(string? TaxId = null, bool? ShowDeleted = null);

/// <summary>
/// Tek bir faturayı ETTN (UUID) ile hedefleyen sorgular: durum ve alıcı yanıtı.
/// </summary>
public sealed record TrendyolEFaturamInvoiceQuery(Guid? InvoiceUuid = null);

/// <summary>
/// POST /api/invoice/documents/earchive/cancel. CompanyId boşsa servis doldurur.
/// </summary>
public sealed record TrendyolEFaturamCancelEArchiveRequest(Guid? InvoiceUuid = null, long? CompanyId = null);

/// <summary>
/// POST /api/invoice/documents/outgoing-einvoice/resend. Etiketi yanlış gönderilen faturada NewTargetAlias verilir.
/// </summary>
public sealed record TrendyolEFaturamReSendEInvoiceRequest(Guid? InvoiceUuid = null, string? NewTargetAlias = null, long? CompanyId = null);

/// <summary>
/// XML dosyasıyla fatura oluştururken dosyanın yanında gönderilen bilgiler (FileInfo / EArchiveFileInfo / EInvoiceFileInfo).
/// CompanyId, UserId ve Source boşsa servis doldurur. TargetAlias yalnızca e-faturada kullanılır.
/// </summary>
public sealed record TrendyolEFaturamFileInfo
{
    public string? LocalReferenceId { get; init; }

    /// <summary>true ise aynı localReferenceId ile daha önce fatura kesilmişse istek reddedilir.</summary>
    public bool? CheckLocalReferenceId { get; init; }

    public bool? AutoInvoiceId { get; init; }

    public string? Prefix { get; init; }

    public string? XsltCode { get; init; }

    public string? Source { get; init; }

    public long? UserId { get; init; }

    public long? CompanyId { get; init; }

    public string? TargetAlias { get; init; }
}

/// <summary>
/// XML ile fatura oluşturmada yüklenecek dosya. Api katmanı IFormFile'ı bu modele çevirir.
/// </summary>
public sealed record TrendyolEFaturamInvoiceFile(string FileName, byte[] Content);

// ══════════════════════════════════════════════════════════════
// Yanıtlar
// ══════════════════════════════════════════════════════════════

/// <summary>
/// Mükellef kaydı (TaxPayer). Aynı VKN'nin birden fazla etiketi (alias) olabilir.
/// </summary>
public sealed record TrendyolEFaturamTaxPayer
{
    public string? TaxId { get; init; }

    /// <summary>Posta kutusu etiketi, örn. urn:mail:defaultpk@firma.com.tr. E-faturada targetAlias olarak kullanılır.</summary>
    public string? Alias { get; init; }

    public string? Title { get; init; }

    public string? GibUserType { get; init; }

    public string? SourceFile { get; init; }

    public DateTime? CreatedAt { get; init; }

    public DateTime? DeletedAt { get; init; }

    public DateTime? AliasCreationTime { get; init; }

    public DateTime? FirstCreationTime { get; init; }

    public string? PostBoxType { get; init; }

    /// <summary>INVOICE | DESPATCH_ADVICE</summary>
    public string? AliasType { get; init; }
}

/// <summary>
/// Oluşturulan faturanın yanıtı (BaseInvoiceResponse + giden e-fatura alanları). Tutarlar kuruştur.
/// Status sayısal koddur: 10 PROCESSING, 20 PROCESSING_DOCUMENT, 29 DOCUMENT_ERROR, 30 CREATED, 40 SENT_TO_GIB,
/// 50 WAITING_FOR_REPLY, 100 DENYING, 105 DENIED, 200 CONFIRMING, 205 CONFIRMED, 305 CANCELLED, 405 FAILED.
/// </summary>
public sealed record TrendyolEFaturamInvoiceResponse
{
    public long? Id { get; init; }

    public bool? AutoInvoiceId { get; init; }

    public string? Currency { get; init; }

    public string? LocalReferenceId { get; init; }

    public int? GibStatusCode { get; init; }

    public Guid? InvoiceUuid { get; init; }

    public string? InvoiceId { get; init; }

    public string? Prefix { get; init; }

    public int? Year { get; init; }

    public int? Rank { get; init; }

    public string? ObjectPath { get; init; }

    public long? UserId { get; init; }

    public string? Source { get; init; }

    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? Status { get; init; }

    /// <summary>E-Arşiv için GİB rapor durumu: REPORTED | READY_TO_BE_REPORTED.</summary>
    public string? GibStatus { get; init; }

    public long? TaxExcludedPrice { get; init; }

    public long? TaxAmount { get; init; }

    public long? DiscountAmount { get; init; }

    public long? Price { get; init; }

    public long? PayableAmount { get; init; }

    public long? TaxInclusiveAmount { get; init; }

    public string? RecipientName { get; init; }

    public string? RecipientSurname { get; init; }

    public string? RecipientTitle { get; init; }

    public string? RecipientTaxId { get; init; }

    public string? ReceiverName { get; init; }

    public string? ReceiverSurname { get; init; }

    public string? ReceiverTitle { get; init; }

    public string? ReceiverTaxId { get; init; }

    public string? Scenario { get; init; }

    public string? InvoiceTypeCode { get; init; }

    public string? XsltCode { get; init; }

    /// <summary>KEP | NOTARY | GIB_PORTAL</summary>
    public string? ExternalCancellationType { get; init; }

    public DateTime? IssuedAt { get; init; }

    public DateTime? CreatedAt { get; init; }

    public DateTime? LastUpdatedAt { get; init; }

    /// <summary>Giden e-fatura: GİB zarf numarası.</summary>
    public Guid? EnvelopeId { get; init; }

    /// <summary>Giden e-fatura: alıcı etiketi.</summary>
    public string? TargetAlias { get; init; }

    public string? ReplyNote { get; init; }

    public int? ReplyGibStatusCode { get; init; }

    /// <summary>APPROVED | AUTO_APPROVED | DENIED | RETURNED</summary>
    public string? ReplyType { get; init; }

    public string? GtbRefNo { get; init; }
}

/// <summary>
/// Fatura durum yanıtı (EArchiveStatusResponse / EInvoiceStatusResponse). Status kodları <see cref="TrendyolEFaturamInvoiceResponse"/> ile aynıdır.
/// </summary>
public sealed record TrendyolEFaturamInvoiceStatusResponse
{
    [JsonConverter(typeof(NumberOrStringJsonConverter))]
    public string? Status { get; init; }

    /// <summary>Yalnızca e-arşiv: REPORTED | READY_TO_BE_REPORTED.</summary>
    public string? GibStatus { get; init; }

    /// <summary>Yalnızca e-fatura: GİB durum kodu.</summary>
    public int? GibStatusCode { get; init; }

    public Guid? InvoiceUuid { get; init; }
}

/// <summary>
/// Giden e-faturaya alıcının verdiği yanıt (SentReply): ticari faturada kabul/red.
/// </summary>
public sealed record TrendyolEFaturamSentReply
{
    public Guid? Uuid { get; init; }

    public int? GibStatus { get; init; }

    public Guid? EnvelopeId { get; init; }

    public Guid? InvoiceUuid { get; init; }

    public DateTime? IssuedAt { get; init; }

    public string? ReceiverTaxId { get; init; }

    public string? Note { get; init; }

    /// <summary>APPROVED | AUTO_APPROVED | DENIED | RETURNED</summary>
    public string? ResponseType { get; init; }

    public int? ReplyStatus { get; init; }
}

/// <summary>
/// Gövdesiz dönen yazma işlemlerinin (iptal, yeniden gönderim) sonucu.
/// </summary>
public sealed record TrendyolEFaturamOperationResult(bool Success, Guid InvoiceUuid);
