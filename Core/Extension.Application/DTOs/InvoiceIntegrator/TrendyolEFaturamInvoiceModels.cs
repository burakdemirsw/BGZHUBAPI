using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.InvoiceIntegrator;

// Trendyol E-Faturam fatura oluşturma istek modelleri (createEArchive / createOutgoingEInvoice).
// Alan adları API ile birebir aynıdır; servis camelCase serileştirir ve null alanları göndermez.
// Tutar alanları (totalAmount, taxAmount, payableAmount vb.) KURUŞ cinsindendir: 114,55 TL → 11455.

/// <summary>
/// E-Arşiv ve giden e-fatura isteklerinin ortak gövdesi (BaseInvoiceRequest).
/// </summary>
public abstract record TrendyolEFaturamInvoiceRequestBase
{
    /// <summary>true ise 16 haneli fatura numarası varsayılan seriden otomatik verilir; false ise invoiceInfo.invoiceId zorunludur.</summary>
    public bool? AutoInvoiceId { get; init; }

    /// <summary>Özel fatura şablonu kodu; boşsa standart görünüm kullanılır.</summary>
    public string? XsltCode { get; init; }

    /// <summary>E-Faturam firma id'si. Boş bırakılırsa servis ayarlardan veya token'dan doldurur.</summary>
    public long? CompanyId { get; init; }

    /// <summary>ERP/muhasebe kaydıyla eşleştirme için yerel referans (en fazla 127 karakter).</summary>
    public string? LocalReferenceId { get; init; }

    /// <summary>Sistemde kayıtlı 3 haneli büyük harf ön-ek (^[A-Z0-9]{3}$); boşsa varsayılan ön-ek.</summary>
    public string? Prefix { get; init; }

    /// <summary>E-Faturam kullanıcı id'si. Boş bırakılırsa servis ayarlardan veya token'dan doldurur.</summary>
    public long? UserId { get; init; }

    /// <summary>PORTAL | WEB | MOBILE | PARTNER. Boşsa servis ayardaki (varsayılan PARTNER) değeri kullanır.</summary>
    public string? Source { get; init; }

    public List<string>? Notes { get; init; }

    public TrendyolEFaturamRecipientInfo? RecipientInfo { get; init; }

    public TrendyolEFaturamCurrencyInfo? CurrencyInfo { get; init; }

    public TrendyolEFaturamInvoiceInfo? InvoiceInfo { get; init; }

    public List<TrendyolEFaturamInvoiceLine>? InvoiceLines { get; init; }

    public TrendyolEFaturamTotalTax? TotalTax { get; init; }

    public TrendyolEFaturamTotalWithholdingTax? TotalWithholdingTax { get; init; }

    public TrendyolEFaturamInvoiceTotal? InvoiceTotal { get; init; }

    public List<TrendyolEFaturamDispatchInfo>? DispatchInfos { get; init; }

    public TrendyolEFaturamOrderInfo? OrderInfo { get; init; }

    /// <summary>Fatura tarihi; boşsa isteğin ulaştığı an kullanılır.</summary>
    public DateTime? IssuedAt { get; init; }

    /// <summary>İnternet satışı e-arşiv faturalarında (1 Temmuz 2024 sonrası) zorunlu gönderi bilgisi.</summary>
    public TrendyolEFaturamDeliveryInfo? DeliveryInfo { get; init; }

    /// <summary>İade faturalarında iade edilen fatura.</summary>
    public TrendyolEFaturamBillingReference? BillingReference { get; init; }

    /// <summary>Birden fazla faturanın iadesinde iade edilen faturalar.</summary>
    public List<TrendyolEFaturamBillingReference>? BillingReferences { get; init; }

    public List<TrendyolEFaturamBankInformation>? BankInfo { get; init; }

    /// <summary>Mikro ihracat faturaları için teslim şekli kodu.</summary>
    public string? DeliveryTypeCode { get; init; }

    /// <summary>HKS KOMISYONCU faturaları için masraf bilgileri.</summary>
    public List<TrendyolEFaturamMarketplaceExpense>? MarketplaceExpenses { get; init; }

    /// <summary>SARJ ve SARJANLIK faturaları için şarj bilgileri.</summary>
    public TrendyolEFaturamChargeInfo? ChargeInfo { get; init; }
}

/// <summary>
/// POST /api/invoice/documents/earchive gövdesi (EArchiveRequest).
/// </summary>
public sealed record TrendyolEFaturamEArchiveRequest : TrendyolEFaturamInvoiceRequestBase
{
    /// <summary>E-ticaret faturalarında purchaseUrl ve paymentMeans zorunludur.</summary>
    public TrendyolEFaturamPaymentInfo? PaymentInfo { get; init; }
}

/// <summary>
/// POST /api/invoice/documents/outgoing-einvoice gövdesi (EInvoiceRequest).
/// </summary>
public sealed record TrendyolEFaturamEInvoiceRequest : TrendyolEFaturamInvoiceRequestBase
{
    /// <summary>Birden fazla etiketi olan alıcıda kullanılacak etiket (alias).</summary>
    public string? TargetAlias { get; init; }

    public TrendyolEFaturamPaymentInfo? PaymentInfo { get; init; }

    /// <summary>KAMU faturaları için ödeme bilgisi.</summary>
    public TrendyolEFaturamPublicInvoicePaymentInfo? PublicInvoicePaymentInfo { get; init; }

    /// <summary>YOLCUBERABER faturaları için aracı firma bilgisi.</summary>
    public TrendyolEFaturamIntermediaryInfo? IntermediaryInfo { get; init; }
}

/// <summary>
/// Alıcı bilgileri (BaseRecipientInfo). Zorunlu: taxId, city, name.
/// </summary>
public sealed record TrendyolEFaturamRecipientInfo
{
    /// <summary>VKN (10 hane) veya TCKN (11 hane).</summary>
    public string? TaxId { get; init; }

    /// <summary>ISO 3166-1 alpha-2 ülke kodu (TR, DE ...).</summary>
    public string? CountryCode { get; init; }

    public string? City { get; init; }

    public string? District { get; init; }

    public string? Address { get; init; }

    public string? PostalCode { get; init; }

    public string? Phone { get; init; }

    public string? Email { get; init; }

    /// <summary>Şahıs adı veya firma ünvanı.</summary>
    public string? Name { get; init; }

    public string? Surname { get; init; }

    public string? TaxOffice { get; init; }

    /// <summary>YOLCUBERABER faturaları için yolcu bilgisi.</summary>
    public TrendyolEFaturamPassengerInfo? PassengerInfo { get; init; }
}

public sealed record TrendyolEFaturamPassengerInfo
{
    public string? PassportNo { get; init; }

    public DateOnly? PassportIssueDate { get; init; }

    public TrendyolEFaturamBankInformation? BankInformation { get; init; }
}

/// <summary>
/// Banka bilgisi (BankInformation). Zorunlu: bankName, bankBranchOfficeName, accountType, accountNumber.
/// </summary>
public sealed record TrendyolEFaturamBankInformation
{
    public string? BankName { get; init; }

    public string? BankBranchOfficeName { get; init; }

    public string? AccountType { get; init; }

    public string? AccountNumber { get; init; }

    public string? PaymentNote { get; init; }
}

public sealed record TrendyolEFaturamCurrencyInfo
{
    /// <summary>ISO 4217 para birimi (TRY, USD ...).</summary>
    public string? Currency { get; init; }

    public bool? HasExchange { get; init; }

    public decimal? CalculationRate { get; init; }

    public string? SourceCurrency { get; init; }

    public string? TargetCurrency { get; init; }

    public DateTime? ExchangeDate { get; init; }
}

/// <summary>
/// Fatura senaryo/tip bilgisi (BaseInvoiceInfo).
/// </summary>
public sealed record TrendyolEFaturamInvoiceInfo
{
    /// <summary>EARSIVFATURA | TEMELFATURA | TICARIFATURA | TEMELIRSALIYE | HKS | IHRACAT | KAMU | ENERJI | ILAC_TIBBICIHAZ | YOLCUBERABERFATURA</summary>
    public string? InvoiceType { get; init; }

    /// <summary>SATIS | IADE | TEVKIFAT | ISTISNA | OZELMATRAH | IHRACKAYITLI | TEVKIFATIADE | SEVK | MATBUDAN | KONAKLAMAVERGISI | SARJ | SARJANLIK | TEKNOLOJIDESTEK | KOMISYONCU | HKSSATIS | HKSKOMISYONCU</summary>
    public string? InvoiceTypeCode { get; init; }

    /// <summary>16 haneli fatura numarası (autoInvoiceId=false ise zorunlu), örn. ABC2024000000001.</summary>
    public string? InvoiceId { get; init; }

    /// <summary>Fatura ETTN; boşsa sistem üretir.</summary>
    public Guid? InvoiceUuid { get; init; }
}

/// <summary>
/// Fatura kalemi (BaseInvoiceLine). Zorunlu: quantity, totalAmount, taxAmount, taxableAmount, taxPercent, itemName,
/// unitPriceAmount, totalDiscountAmount. Tutarlar kuruştur.
/// </summary>
public sealed record TrendyolEFaturamInvoiceLine
{
    /// <summary>Birim kodu: C62 (adet), KGM (kg), LTR, MTR, SET, PR (çift) ...</summary>
    public string? UnitCode { get; init; }

    public decimal? Quantity { get; init; }

    public long? TotalAmount { get; init; }

    public long? TaxAmount { get; init; }

    public long? TaxableAmount { get; init; }

    public int? TaxPercent { get; init; }

    public string? TaxName { get; init; }

    public string? TaxCode { get; init; }

    public string? ItemName { get; init; }

    public decimal? UnitPriceAmount { get; init; }

    public long? TotalDiscountAmount { get; init; }

    public TrendyolEFaturamWithholdingTax? WithholdingTax { get; init; }

    public TrendyolEFaturamTotalTax? TotalTax { get; init; }

    /// <summary>IHRACAT faturaları için teslim/gönderim bilgisi.</summary>
    public TrendyolEFaturamExportInfo? ExportInfo { get; init; }

    /// <summary>Menşei ülke kodu (ISO 3166-1 alpha-2).</summary>
    public string? OriginCode { get; init; }

    public TrendyolEFaturamExportRegisteredAdditionalInfo? ExportRegisteredAdditionalInfo { get; init; }

    public TrendyolEFaturamTechnologySupportInfo? TechnologySupportInfo { get; init; }

    public TrendyolEFaturamMedicalInvoiceInfo? MedicalInvoiceInfo { get; init; }

    public TrendyolEFaturamMarketplaceSaleTypeInvoiceInfo? MarketplaceSaleTypeInvoiceInfo { get; init; }

    public string? MicroExportRequiredCustomsId { get; init; }

    public string? ChargeUnitSerialNo { get; init; }
}

/// <summary>
/// Tevkifat (WithholdingTax). Zorunlu: taxAmount, percent, taxTypeCode, name.
/// </summary>
public sealed record TrendyolEFaturamWithholdingTax
{
    public long? TaxAmount { get; init; }

    public int? Percent { get; init; }

    public string? TaxTypeCode { get; init; }

    public string? Name { get; init; }
}

/// <summary>
/// Toplam vergi (TotalTax). Zorunlu: totalTaxAmount, subTotalTaxes.
/// </summary>
public sealed record TrendyolEFaturamTotalTax
{
    public long? TotalTaxAmount { get; init; }

    public List<TrendyolEFaturamSubTotalTax>? SubTotalTaxes { get; init; }
}

/// <summary>
/// Vergi kırılımı (SubTotalTax). Zorunlu: taxableAmount, taxAmount.
/// </summary>
public sealed record TrendyolEFaturamSubTotalTax
{
    public long? TaxableAmount { get; init; }

    public long? TaxAmount { get; init; }

    /// <summary>KDV | OTV_1 | OTV_2 | OTV_3 | OTV_3A | OTV_3B | OTV_3C | OTV_4 | KONAKLAMA | OIV | STAMP_TAX | TRT_SHARE | PASTURE_FUND | STOCK_REGISTRATION_FEE</summary>
    public string? TaxType { get; init; }

    public decimal? Percent { get; init; }

    public decimal? TaxUnitPrice { get; init; }

    public string? TaxCode { get; init; }

    public string? Name { get; init; }

    public string? TaxExemptionReason { get; init; }

    public int? TaxExemptionReasonCode { get; init; }
}

public sealed record TrendyolEFaturamTotalWithholdingTax
{
    public long? TotalTaxAmount { get; init; }

    public List<TrendyolEFaturamWithholdingTax>? SubWithholdingTaxes { get; init; }
}

public sealed record TrendyolEFaturamExportInfo
{
    public TrendyolEFaturamExportDeliveryInfo? Delivery { get; init; }

    public TrendyolEFaturamExportShipmentInfo? Shipment { get; init; }
}

public sealed record TrendyolEFaturamExportDeliveryInfo
{
    public string? City { get; init; }

    public string? Country { get; init; }

    public string? DeliveryTypeCode { get; init; }
}

public sealed record TrendyolEFaturamExportShipmentInfo
{
    public string? RequiredCustomsId { get; init; }

    public string? TransportMeanCode { get; init; }

    public string? PackagingTypeCode { get; init; }

    public int? PackagingQuantity { get; init; }
}

public sealed record TrendyolEFaturamExportRegisteredAdditionalInfo
{
    public string? LineId { get; init; }

    public string? RequiredCustomsId { get; init; }
}

public sealed record TrendyolEFaturamTechnologySupportInfo
{
    /// <summary>TELEPHONE | TABLET</summary>
    public string? TechnologySupportType { get; init; }

    public string? Imei { get; init; }

    public string? Imei2 { get; init; }

    public string? Imei3 { get; init; }
}

public sealed record TrendyolEFaturamMedicalInvoiceInfo
{
    /// <summary>MEDICINE | MEDICAL_DEVICE | OTHER</summary>
    public string? MedicalProductType { get; init; }

    public List<TrendyolEFaturamMedicineAdditionalInfo>? MedicineAdditionalInfo { get; init; }

    public List<TrendyolEFaturamMedicalDeviceAdditionalInfo>? MedicalDeviceAdditionalInfo { get; init; }
}

public sealed record TrendyolEFaturamMedicineAdditionalInfo
{
    public string? GtinNo { get; init; }

    public string? BatchNo { get; init; }

    public string? SequenceNo { get; init; }

    public DateOnly? ExpirationDate { get; init; }
}

public sealed record TrendyolEFaturamMedicalDeviceAdditionalInfo
{
    public string? ProductNo { get; init; }

    public string? BatchNo { get; init; }

    public string? SequenceNo { get; init; }

    public DateOnly? ManufacturingDate { get; init; }
}

public sealed record TrendyolEFaturamMarketplaceSaleTypeInvoiceInfo
{
    public string? TagNo { get; init; }

    public string? ProductOwnerName { get; init; }

    public string? ProductOwnerTaxId { get; init; }
}

/// <summary>
/// Fatura toplamları (BaseInvoiceTotal), kuruş. Zorunlu: lineExtensionAmount, taxExclusiveAmount, taxInclusiveAmount, payableAmount.
/// </summary>
public sealed record TrendyolEFaturamInvoiceTotal
{
    public long? LineExtensionAmount { get; init; }

    public long? TaxExclusiveAmount { get; init; }

    public long? TaxInclusiveAmount { get; init; }

    public long? PayableAmount { get; init; }

    public long? AllowanceTotalAmount { get; init; }
}

public sealed record TrendyolEFaturamDispatchInfo
{
    public string? DispatchId { get; init; }

    public DateOnly? DispatchDate { get; init; }
}

public sealed record TrendyolEFaturamOrderInfo
{
    public string? OrderId { get; init; }

    public DateOnly? OrderDate { get; init; }
}

/// <summary>
/// Gönderi bilgisi (BaseDocumentDeliveryInfo). Zorunlu: carrierTaxId, carrierName, sentAt.
/// </summary>
public sealed record TrendyolEFaturamDeliveryInfo
{
    public string? CarrierTaxId { get; init; }

    public string? CarrierName { get; init; }

    public string? CarrierSurname { get; init; }

    public DateOnly? SentAt { get; init; }
}

/// <summary>
/// İade edilen fatura referansı. Zorunlu: invoiceId, issueDate.
/// </summary>
public sealed record TrendyolEFaturamBillingReference
{
    public string? InvoiceId { get; init; }

    public DateOnly? IssueDate { get; init; }

    /// <summary>IADE</summary>
    public string? TypeCode { get; init; }
}

public sealed record TrendyolEFaturamMarketplaceExpense
{
    /// <summary>HKSKOMISYON | HKSKOMISYONKDV | HKSNAVLUN | HKSNAVLUNKDV | HKSHAMMALIYE | ... | HKSDIGERKDV</summary>
    public string? Type { get; init; }

    public decimal? Rate { get; init; }

    public decimal? Amount { get; init; }
}

public sealed record TrendyolEFaturamChargeInfo
{
    public string? LicensePlate { get; init; }

    public DateTime? StartAt { get; init; }

    public DateTime? EndAt { get; init; }

    public string? VehicleIdentificationNo { get; init; }

    public List<TrendyolEFaturamEsuReportInfo>? EsuReportInfo { get; init; }
}

public sealed record TrendyolEFaturamEsuReportInfo
{
    public string? Id { get; init; }

    public DateOnly? Date { get; init; }
}

/// <summary>
/// Ödeme bilgisi (BaseDocumentPaymentInfo). E-Arşiv internet satışında purchaseUrl ve paymentMeans zorunludur.
/// </summary>
public sealed record TrendyolEFaturamPaymentInfo
{
    /// <summary>Satın alınan web sitesi (2-255 karakter).</summary>
    public string? PurchaseUrl { get; init; }

    public string? PaymentAgentName { get; init; }

    public string? PaymentType { get; init; }

    public DateTime? PaymentDate { get; init; }

    public DateTime? PaymentDueDate { get; init; }

    /// <summary>CREDIT_CARD | EFT | ON_DELIVERY | MEDIATOR | OTHER</summary>
    public string? PaymentMeans { get; init; }

    public string? InstructionNote { get; init; }
}

public sealed record TrendyolEFaturamPublicInvoicePaymentInfo
{
    public string? BankName { get; init; }

    public string? BankBranchOfficeName { get; init; }

    public string? AccountType { get; init; }

    public string? AccountNumber { get; init; }

    /// <summary>Ödemeyi yapacak kurumun VKN'si.</summary>
    public string? PayerTaxId { get; init; }
}

public sealed record TrendyolEFaturamIntermediaryInfo
{
    public string? TaxId { get; init; }

    public string? Title { get; init; }

    public string? Alias { get; init; }

    public string? Country { get; init; }

    public string? CountryCode { get; init; }

    public string? City { get; init; }

    public string? District { get; init; }
}
