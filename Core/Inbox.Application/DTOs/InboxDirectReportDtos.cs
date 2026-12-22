using System;
using System.Collections.Generic;

namespace Inbox.Application.DTOs;

/// <summary>Sosyal medya mesajlarının raporu; tarihler Türkiye günüdür (yyyy-MM-dd, ikisi de dahil), boşsa son 30 gün.</summary>
public sealed record InboxDirectReportRequest(DateTime? StartDate, DateTime? EndDate);

/// <summary>
/// Sosyal medya (Instagram, WhatsApp) mesajlarının dönem özeti: yazışmalar, AI / temsilci payı, cevap bekleyenler, kanallara göre
/// dağılım ve günlük seyir. Yalnız kullanıcının Sohbetler'de görebildiği hesaplar sayılır; gizlenen yazışmalar sayılmaz.
/// WaitingCount: şu an firmanın cevabını bekleyen yazışmalar (dönemden bağımsız, Sohbetler'deki "Bekleyen").
/// </summary>
public sealed record InboxDirectReportResponse(
    DateTime StartDate,
    DateTime EndDate,
    InboxDirectReportTotals Totals,
    InboxDirectReportResolution Resolution,
    int WaitingCount,
    IReadOnlyList<InboxDirectReportPlatform> Platforms,
    IReadOnlyList<InboxDirectReportDay> Days);

/// <summary>
/// Conversations: dönemde müşterinin yazdığı yazışmalar. AssistantMessages: asistanın gönderdiği mesajlar (metin ve ürün kartı ayrı
/// mesajdır). AgentMessages: temsilcinin panelden ya da kanalın kendi uygulamasından yazdıkları.
/// </summary>
public sealed record InboxDirectReportTotals(int Conversations, int CustomerMessages, int AssistantMessages, int AgentMessages);

/// <summary>
/// Dönemde müşterinin yazdığı yazışmaların sonucu: AiOnly yalnız AI cevapladı, Agent temsilci de yazdı, Unanswered dönemde kimse
/// cevaplamadı. AiRate: AiOnly'nin yazışmalara oranı (0-100, bir ondalık).
/// </summary>
public sealed record InboxDirectReportResolution(int AiOnly, int Agent, int Unanswered, decimal AiRate);

/// <summary>Kanal (Instagram, WhatsApp): adı hesabın eklentisinden gelir; aynı kanalın hesapları toplanır.</summary>
public sealed record InboxDirectReportPlatform(string Code, string Name, int Conversations, int CustomerMessages);

/// <summary>Dönemin bir günü (Türkiye); bütün günler sırayla gelir, kaydı olmayan gün 0'dır.</summary>
public sealed record InboxDirectReportDay(DateTime Date, int Conversations, int CustomerMessages, int AssistantMessages);
