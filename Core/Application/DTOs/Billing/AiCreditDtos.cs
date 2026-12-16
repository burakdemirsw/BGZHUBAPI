#nullable enable

using System;
using System.Collections.Generic;

namespace Application.DTOs.Billing;

/// <summary>dbo.AiCreditTransactions.TypeCode</summary>
public static class AiCreditTransactionTypes
{
    public const string Load = "LOAD";
    public const string Manual = "MANUAL";
}

/// <summary>dbo.AiCreditWallets.AlertLevel</summary>
public static class AiCreditAlertLevels
{
    public const byte None = 0;
    public const byte Low = 1;
    public const byte Exhausted = 2;
}

/// <summary>
/// Şirketin AI kredisi. Kalan = aylık kredinin kalanı + biriken kredi. Müşteriye de döndüğü için dolar maliyeti ve kâr
/// payı burada yazmaz.
/// </summary>
/// <param name="IsUnlimited">AI kullanımı krediden düşmez (özel anlaşma); diğer sayılara bakılmaz.</param>
/// <param name="MonthlyCredits">Lisansların bu dönem verdiği toplam kredi.</param>
/// <param name="UsedCredits">Bu dönem harcanan kredi (birikenden harcanan dahil).</param>
/// <param name="LoadedCredits">Biriken kredi: yüklenen + önceki dönemlerden kalan lisans kredisi; dönem ya da lisans bitince silinmez.</param>
/// <param name="PeriodEnd">Yeni aylık kredinin ekleneceği tarih; lisansı yoksa boş.</param>
/// <param name="ApproxAnswers">Kalan krediyle alınabilecek yaklaşık AI cevabı.</param>
public record AiCreditStatus(
    bool IsUnlimited,
    decimal MonthlyCredits,
    decimal UsedCredits,
    decimal LoadedCredits,
    decimal RemainingCredits,
    DateTime? PeriodEnd,
    int ApproxAnswers,
    bool IsLow,
    bool IsExhausted);

/// <summary>Abonelik ve Kredi'deki kredi yükleme alanı; tutarlar KDV hariç dolar, tahsilat TL'dir.</summary>
/// <param name="CreditsPerPaidUsd">Ödenen 1 dolara verilen kredi; ekran tutar seçilirken krediyi bununla gösterir.</param>
/// <param name="UsdRate">Güncel TCMB dolar satış kuru; ödenecek TL'nin ön gösterimi için.</param>
public record AiCreditLoadOptions(
    decimal MinAmount,
    decimal MaxAmount,
    IReadOnlyList<decimal> PresetAmounts,
    decimal CreditsPerPaidUsd,
    decimal UsdRate,
    decimal AnswersPerCredit,
    string ProductCode);

/// <summary>Yüklenecek tutarın kredi karşılığı.</summary>
/// <param name="ListPrice">Seçilen / alınan tutar (KDV hariç), ListCurrency cinsinden.</param>
/// <param name="AmountTry">Tutarın TL karşılığı (KDV hariç).</param>
/// <param name="CreditUsd">Kâr payı düşülünce cüzdana yazılacak dolar.</param>
public record AiCreditQuote(
    decimal ListPrice, string ListCurrency, decimal AmountTry, decimal MarginPercent, decimal UsdRate, decimal CreditUsd, decimal Credits);

/// <summary>Kredi Ayarları (yalnız Sistem Yöneticisi); yükleme tutarları KDV hariç dolar.</summary>
/// <param name="UsdRate">Son TCMB dolar satış kuru; okunamadıysa boş.</param>
/// <param name="ActualAnswerCostUsd">Son 30 günde AI Sohbet'te bir cevabın gerçek ortalama maliyeti; veri azsa boş.</param>
public record AiCreditSettingsResponse(
    decimal MarginPercent,
    decimal CreditsPerUsd,
    decimal MinLoadUsd,
    decimal MaxLoadUsd,
    IReadOnlyList<decimal> PresetUsdAmounts,
    int LowCreditPercent,
    decimal AnswerCostUsd,
    bool AllowWithoutPlan,
    decimal? UsdRate,
    decimal? ActualAnswerCostUsd,
    string ProductCode);

/// <param name="ProductCode">AI kredisinin ürün kodu; boş (null) gelirse değişmez.</param>
public record SaveAiCreditSettingsRequest(
    decimal MarginPercent,
    decimal CreditsPerUsd,
    decimal MinLoadUsd,
    decimal MaxLoadUsd,
    List<decimal>? PresetUsdAmounts,
    int LowCreditPercent,
    decimal AnswerCostUsd,
    bool AllowWithoutPlan,
    string? ProductCode = null);

/// <summary>
/// Sistem Yöneticisi'nin kredi eklemesi. AmountTry (KDV hariç) alınan ödemenin karşılığıdır (havale vb., ödeme kaydı da
/// yazılır); Credits ücretsiz ekleme ya da eksi sayıyla düzeltmedir. İkisinden yalnız biri verilir.
/// </summary>
public record AddAiCreditRequest(Guid CompanyId, decimal? AmountTry, decimal? Credits, string? PaymentMethod, string? Note);

/// <summary>Cüzdana yazılacak kredi hareketi.</summary>
public record AiCreditEntry(Guid CompanyId, string TypeCode, decimal CreditUsd, Guid? PaymentId = null, string? Note = null, Guid? UserId = null);
