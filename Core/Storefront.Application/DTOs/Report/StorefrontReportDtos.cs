using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.Report;

/// <summary>
/// Panel: asistanın Raporlar ekranı. Tarihler Türkiye günüdür, ikisi de dahildir; boşsa son 30 gün, en fazla 366 gün.
/// </summary>
public sealed record StorefrontReportRequest(
    DateTime? StartDate = null,
    DateTime? EndDate = null);

/// <summary>
/// Dönemin toplamı. Conversations dönemde ziyaretçinin yazdığı sohbet sayısıdır; mesaj sayıları dönemde yazılanlardır.
/// </summary>
public sealed record StorefrontReportTotals(int Conversations, int VisitorMessages, int AssistantReplies, int OperatorReplies);

/// <summary>
/// Sohbetlerin kimin tarafından cevaplandığı; dört sayının toplamı <see cref="StorefrontReportTotals.Conversations"/>'tır.
/// Operator: temsilci dönemde en az bir mesaj yazdı. WaitingOperator: temsilci yazmadı, yetkili isteği hâlâ açık.
/// AiOnly: yalnız asistan cevapladı. Unanswered: cevap yazılmadı (ör. asistan kapalı). AiRate: AiOnly'nin yüzdesi.
/// </summary>
public sealed record StorefrontReportResolution(int AiOnly, int Operator, int WaitingOperator, int Unanswered, decimal AiRate);

/// <summary>
/// Ziyaretçinin cevapsız ilk mesajından ilk cevaba geçen süre (saniye); cevabı kim yazdıysa onun sayısına girer.
/// Count ölçülen cevap sayısıdır; hiç yoksa süreler null.
/// </summary>
public sealed record StorefrontReportResponseTime(int Count, int? AverageSeconds, int? MedianSeconds);

public sealed record StorefrontReportResponseTimes(StorefrontReportResponseTime Assistant, StorefrontReportResponseTime Operator);

/// <summary>
/// Mesai saatleri dışında yazılan mesajlar. Saatler sitenin Ayarlar → Mesai Saatleri'ndendir (bildirim kapalı olsa da);
/// saat girilmemişse hafta içi 09:00–18:00 sayılır ve IsDefaultSchedule true döner. ScheduleText hesapta kullanılan
/// saatlerdir; sitelerin saatleri farklıysa "; " ile ayrılır.
/// </summary>
public sealed record StorefrontReportOutOfHours(
    int VisitorMessages,
    int AssistantReplies,
    int Conversations,
    bool IsDefaultSchedule,
    string ScheduleText);

/// <summary>Kazanç hesabının varsayımları. IsDefault: şirket kaydetmedi, varsayılanlar kullanılıyor.</summary>
public sealed record StorefrontReportSettingsResponse(decimal MinutesPerReply, int MonthlyWorkHours, decimal? HourlyCost, bool IsDefault);

/// <summary>Kazanç hesabının varsayımları; HourlyCost boşsa maliyet kazancı hesaplanmaz.</summary>
public sealed record StorefrontReportSettingsRequest(decimal MinutesPerReply, int MonthlyWorkHours, decimal? HourlyCost);

/// <summary>
/// Asistanın üstlendiği iş. SavedHours = asistan cevabı × MinutesPerReply / 60. EquivalentStaff: bu sürenin dönemin
/// uzunluğuna göre kaç tam zamanlı temsilciye denk geldiği. CostSaving: SavedHours × HourlyCost (TL); maliyet girilmediyse null.
/// </summary>
public sealed record StorefrontReportSavings(
    StorefrontReportSettingsResponse Assumptions,
    decimal SavedHours,
    decimal EquivalentStaff,
    decimal? CostSaving);

/// <summary>Bir günün (Türkiye) sayıları; mesaj olmayan günler de sıfırla döner. Conversations: o gün başlayan sohbetler.</summary>
public sealed record StorefrontReportDay(DateTime Date, int Conversations, int VisitorMessages, int AssistantReplies, int OperatorReplies);

/// <summary>Günün saatine (Türkiye, 0–23) göre ziyaretçi mesajları; 24 saat de döner.</summary>
public sealed record StorefrontReportHour(int Hour, int VisitorMessages);

/// <summary>Sipariş sayısı ve tutarı (TL).</summary>
public sealed record StorefrontReportSalesRow(int Orders, decimal Revenue);

/// <summary>
/// Sohbetten gelen satış; siparişin tarihine göre. InChat: sohbette verilen. OnSite: ziyaretçi sohbete son yazmasından
/// WindowDays gün içinde sitede verdi; kesin: telefonu ya da üyeliği sohbettekiyle aynı ve sohbette konuşulan ürünü aldı (ya da
/// tarayıcısı bildirdi). Probable: telefon ya da üyelik aynı, ama sohbette konuşulan ürün alınmadı (olası); TotalRevenue'ya
/// katılmaz. Tutarlar KDV ve kargo dahildir. İptal / iade edilen ve ödemesi tamamlanmayan site siparişi sayılmaz (Cancelled).
/// UnconfirmedOnSite: tutarı yalnız tarayıcının bildirdiği, siteden henüz okunmamış sipariş.
/// OrderRate: yüz sohbete düşen sipariş (InChat + OnSite).
/// </summary>
public sealed record StorefrontReportSales(
    StorefrontReportSalesRow InChat,
    StorefrontReportSalesRow OnSite,
    StorefrontReportSalesRow Probable,
    decimal TotalRevenue,
    int UnconfirmedOnSite,
    int Cancelled,
    decimal OrderRate,
    int WindowDays);

/// <summary>StartDate ve EndDate uygulanan dönemdir.</summary>
public sealed record StorefrontReportResponse(
    DateTime StartDate,
    DateTime EndDate,
    StorefrontReportTotals Totals,
    StorefrontReportResolution Resolution,
    StorefrontReportResponseTimes ResponseTimes,
    StorefrontReportOutOfHours OutOfHours,
    StorefrontReportSavings Savings,
    IReadOnlyList<StorefrontReportDay> Days,
    IReadOnlyList<StorefrontReportHour> Hours,
    StorefrontReportSales Sales);
