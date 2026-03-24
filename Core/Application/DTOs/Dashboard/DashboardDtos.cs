using System;
using System.Collections.Generic;

namespace Application.DTOs.Dashboard;

// ══════════════════════════════════════
//  Endpoint 1: Aylık Özet İstatistikler
// ══════════════════════════════════════

public record MonthlySummaryResponse(
    int CustomerCount,
    int ProductCount,
    int OrderCount,
    decimal TotalRevenue);

// ══════════════════════════════════════
//  Endpoint 2: Son X Günlük Satışlar
// ══════════════════════════════════════

public record DailySalesItem(
    DateOnly Date,
    int OrderCount,
    decimal Revenue);

public record DailySalesResponse(
    int Days,
    List<DailySalesItem> Items);

// ══════════════════════════════════════
//  Endpoint 3: Entegrasyon / Sosyal Medya Sayıları
// ══════════════════════════════════════

public record IntegrationCountsResponse(
    int IntegrationUserCount,
    int SocialMediaAccountCount);

// ══════════════════════════════════════
//  Endpoint 4: Son X Günlük AI Yanıt Sayısı
// ══════════════════════════════════════

public record DailyAiReplyItem(
    DateOnly Date,
    int ReplyCount);

public record DailyAiRepliesResponse(
    int Days,
    List<DailyAiReplyItem> Items);
