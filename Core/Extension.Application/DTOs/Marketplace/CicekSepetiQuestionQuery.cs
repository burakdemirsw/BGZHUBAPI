using System;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Çiçeksepeti ürün soruları listeleme parametreleri (GET /sellerquestions).
/// Id verilmezse CreateStartDate ve CreateEndDate zorunludur; aralık en fazla 32 gün.
/// </summary>
/// <param name="Id">Tek soruyu (chat id) getirir.</param>
/// <param name="ProductCode">Ürün kodu filtresi.</param>
/// <param name="Answered">true cevaplanan, false cevaplanmayan; boşsa tümü.</param>
/// <param name="CreateStartDate">Bu tarihten sonra sorulan sorular.</param>
/// <param name="CreateEndDate">Bu tarihten önce sorulan sorular.</param>
/// <param name="BranchActionId">Satıcının seçtiği işlem türü (1 Soru ve Cevabı Yayınla, 2 Cevabı Sadece Müşteriye Gönder, 3 Uygunsuz İçerik, 4 Başka Satıcıya Ait Soru).</param>
/// <param name="AgentActionId">Çağrı merkezinin "uygunsuz içerik" talebine verdiği cevap.</param>
/// <param name="Approve">true sitede yayınlanmış, false yayınlanmamış.</param>
/// <param name="SortType">A-Z sıralama.</param>
/// <param name="SortField">Oluşturulma tarihi / cevaplanma durumu sıralaması.</param>
/// <param name="Page">Sayfa numarası (Çiçeksepeti örneği 1'den başlar).</param>
public sealed record CicekSepetiQuestionQuery(
    string? Id = null,
    string? ProductCode = null,
    bool? Answered = null,
    DateTime? CreateStartDate = null,
    DateTime? CreateEndDate = null,
    int? BranchActionId = null,
    int? AgentActionId = null,
    bool? Approve = null,
    int? SortType = null,
    int? SortField = null,
    int Page = 1);

/// <summary>
/// Çiçeksepeti ürün sorusuna işlem isteği (PUT /sellerquestions/{id}). Alan zorunlulukları BranchActionId'ye bağlıdır:
/// 1 → Answer zorunlu; 2 → Answer + BranchActionDetailId zorunlu; 3 → BranchDescription zorunlu; 4 → diğer alanlar boş.
/// </summary>
/// <param name="QuestionId">Sorunun (chat) id değeri.</param>
/// <param name="BranchActionId">1 Soru ve Cevabı Yayınla, 2 Cevabı Sadece Müşteriye Gönder, 3 Uygunsuz İçerik, 4 Başka Satıcıya Ait Soru.</param>
/// <param name="Answer">Müşteriye verilen cevap.</param>
/// <param name="BranchActionDetailId">İşlem alt türü (GET /sellerquestions/actions); yalnızca 2'de verilir.</param>
/// <param name="BranchDescription">Çağrı merkezine not; yalnızca 3'te (uygunsuz içerik) verilir.</param>
public sealed record CicekSepetiAnswerQuestionRequest(
    string? QuestionId = null,
    int? BranchActionId = null,
    string? Answer = null,
    int? BranchActionDetailId = null,
    string? BranchDescription = null);
