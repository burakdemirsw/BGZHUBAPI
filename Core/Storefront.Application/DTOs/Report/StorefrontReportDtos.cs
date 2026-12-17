using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.Report;

/// <summary>
/// Panel: asistanın Raporlar ekranı. Tarihler Türkiye günüdür, ikisi de dahildir; boşsa son 30 gün, en fazla 366 gün.
/// </summary>
/// <param name="CompanyId">Boşsa kullanıcının şirketi; başka şirketi yalnız Sistem Yöneticisi isteyebilir.</param>
public sealed record StorefrontReportRequest(
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    Guid? CompanyId = null);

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

/// <summary>
/// Günün saatine (Türkiye, 0–23) göre ziyaretçi mesajları ve sohbetler; 24 saat de döner. Conversations: ziyaretçinin dönemdeki
/// ilk mesajını o saatte yazdığı sohbetler; toplamı <see cref="StorefrontReportTotals.Conversations"/>'tır.
/// </summary>
public sealed record StorefrontReportHour(int Hour, int VisitorMessages, int Conversations);

/// <summary>Sipariş sayısı ve tutarı (TL).</summary>
public sealed record StorefrontReportSalesRow(int Orders, decimal Revenue);

/// <summary>Sepet sayısı ve içindeki ürünlerin tutarı (TL, son okunan fiyatlarla; kargo dahil değildir).</summary>
public sealed record StorefrontReportCartRow(int Carts, decimal Amount);

/// <summary>
/// Sohbetten gelen satış; siparişin tarihine göre. TotalRevenue iki parçadır: Direct (direkt katkı) = InChat (sohbette
/// verilen) + FromCart (ürünü sohbette sepete ekledi, siparişi sonra sitede verdi); Indirect (dolaylı katkı) = ürünü sohbette
/// konuştu, sepete eklemeden sonra sitede aldı. Sitede verilen (OnSite = FromCart + Indirect) ziyaretçinin sohbete son
/// yazmasından WindowDays gün içindedir ve kesindir: telefonu ya da üyeliği sohbettekiyle aynı ve sohbette konuşulan ürünü aldı
/// (ya da tarayıcısı bildirdi). Probable: telefon ya da üyelik aynı, ama sohbette konuşulan ürün alınmadı (olası); ciroya
/// katılmaz. InCart (sepette bekleyen): ürünü sohbette sepete ekledi, henüz sipariş vermedi; sepetin son değiştiği güne göredir ve
/// ciroya katılmaz, sipariş verince Direct'e geçer. Sipariş tutarları KDV ve kargo dahildir. İptal / iade edilen ve ödemesi
/// tamamlanmayan site siparişi sayılmaz (Cancelled).
/// UnconfirmedOnSite: tutarı yalnız tarayıcının bildirdiği, siteden henüz okunmamış sipariş.
/// OrderRate: yüz sohbete düşen sipariş (Direct + Indirect).
/// </summary>
public sealed record StorefrontReportSales(
    StorefrontReportSalesRow Direct,
    StorefrontReportSalesRow InChat,
    StorefrontReportSalesRow FromCart,
    StorefrontReportSalesRow Indirect,
    StorefrontReportSalesRow OnSite,
    StorefrontReportSalesRow Probable,
    StorefrontReportCartRow InCart,
    decimal TotalRevenue,
    int UnconfirmedOnSite,
    int Cancelled,
    decimal OrderRate,
    int WindowDays);

/// <summary>Sohbetten gelen satışın siparişlerinin grupları; adlar <see cref="StorefrontReportSales"/>'in alanlarıyla aynıdır.</summary>
public static class StorefrontReportSalesGroups
{
    /// <summary>Direkt katkı: sohbette verilen sipariş.</summary>
    public const string InChat = "inChat";
    /// <summary>Direkt katkı: ürün sohbette sepete eklendi, sipariş sonra sitede verildi.</summary>
    public const string FromCart = "fromCart";
    /// <summary>Dolaylı katkı: ürün sohbette konuşuldu, sepete eklenmeden sonra sitede alındı.</summary>
    public const string Indirect = "indirect";
    /// <summary>Olası satış; ciroya katılmaz.</summary>
    public const string Probable = "probable";
    /// <summary>Sepette bekleyen: ürün sohbette sepete eklendi, sipariş henüz verilmedi; ciroya katılmaz.</summary>
    public const string InCart = "inCart";
    /// <summary>İptal / iade edilen ya da ödemesi tamamlanmayan site siparişi; sayılmaz.</summary>
    public const string Cancelled = "cancelled";
}

/// <summary>
/// Sohbetten gelen satışı oluşturan tek sipariş ya da siparişe dönmemiş sepet. Group: <see cref="StorefrontReportSalesGroups"/>. OrderDate siparişin verildiği
/// an (UTC). Amount KDV ve kargo dahil TL; sitede verilende tutar henüz okunmadıysa null ya da tarayıcının bildirdiğidir
/// (IsAmountConfirmed false). MatchType siparişin sohbete neden bağlandığıdır: <c>site</c> ziyaretçinin tarayıcısı bildirdi,
/// <c>product</c> telefon ya da üyelik aynı ve sohbette konuşulan ürün alındı, <c>phone</c> yalnız telefon, <c>member</c> yalnız
/// üyelik aynı; sohbette verilende null. StatusName siparişin sitedeki son durumu; sohbette verilende null. CancelStatus: müşteri
/// sohbette verdiği siparişi sonradan sohbetten iptal ettiyse <c>cancelled</c> / <c>requested</c>. LastMessageDate: siparişten önce
/// müşterinin sohbete son yazdığı an (UTC); sohbette verilende null. Sepette bekleyende (inCart) sipariş no yoktur: OrderDate sepetin
/// son değiştiği an, Amount sepetteki ürünlerin tutarıdır (kargo hariç), ProductSummary ürünler, CartStage müşterinin kaldığı adımdır
/// (<see cref="Order.StorefrontDraftOrderStages"/>); ikisi siparişlerde null.
/// </summary>
public sealed record StorefrontReportSalesOrder(
    string Group,
    string? MatchType,
    string? OrderNumber,
    DateTime OrderDate,
    decimal? Amount,
    bool IsAmountConfirmed,
    string? StatusName,
    string? CancelStatus,
    Guid SessionId,
    DateTime? LastMessageDate,
    string? CustomerName,
    string? CustomerPhone,
    string? ProductSummary,
    string? CartStage);

/// <summary>Dönemin sohbetten gelen siparişleri ve sepette bekleyenler (en yeni önce). StartDate ve EndDate uygulanan dönemdir.</summary>
public sealed record StorefrontReportSalesOrdersResponse(
    DateTime StartDate,
    DateTime EndDate,
    IReadOnlyList<StorefrontReportSalesOrder> Orders);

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
