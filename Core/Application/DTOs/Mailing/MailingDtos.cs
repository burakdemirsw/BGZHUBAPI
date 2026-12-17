#nullable enable

using System;
using System.Collections.Generic;
using Domain.Entities;

namespace Application.DTOs.Mailing;

/// <summary>Mailin yazılan kısmı. Metin düz yazıdır; biçim işaretleri MailRenderer'da.</summary>
/// <param name="ButtonUrl">https adresi ya da "/" ile başlayan panel adresi.</param>
public record MailContentDto(
    string Subject,
    string Heading,
    string Body,
    string? ImageUrl = null,
    string? ButtonText = null,
    string? ButtonUrl = null) : IMailContent;

// ── Şablonlar ──

/// <param name="Code">Hazır şablonun kodu; Sistem Yöneticisi'nin eklediği şablonda boş.</param>
/// <param name="IsAutomatic">Kendiliğinden gider (toplu gönderimde kullanılmaz).</param>
/// <param name="Trigger">Ne zaman gittiği.</param>
/// <param name="IsCustomized">Hazır metin panelde değiştirilmiş; varsayılana döndürülebilir.</param>
/// <param name="Variables">Metinde kullanılabilecek {{…}} alanları.</param>
public record MailTemplateResponse(
    Guid? Id,
    string? Code,
    string Name,
    string Category,
    MailContentDto Content,
    bool IsActive,
    bool IsAutomatic,
    string? Trigger,
    bool IsCustomized,
    IReadOnlyList<string> Variables,
    DateTime? UpdatedDate);

/// <summary>Code dolu: hazır şablon düzenlenir. Id dolu: eklenen şablon düzenlenir. İkisi de boş: yeni şablon.</summary>
public record SaveMailTemplateRequest(
    Guid? Id,
    string? Code,
    string Name,
    string Category,
    MailContentDto Content,
    bool IsActive = true);

/// <summary>Hazır şablon (Code) varsayılan metnine döner, eklenen şablon (Id) silinir.</summary>
public record RemoveMailTemplateRequest(Guid? Id, string? Code);

/// <summary>Örnek bilgilerle önizleme ya da oturumdaki kullanıcıya deneme maili.</summary>
/// <param name="TemplateCode">Kendiliğinden giden şablonun kodu; kullanılabilecek alanlar ona göredir.</param>
public record MailPreviewRequest(string Category, MailContentDto Content, string? TemplateCode = null);

public record MailPreviewResponse(string Subject, string Html);

// ── Toplu gönderim ──

/// <param name="CompanyIds">Yalnız MailAudiences.Selected'da.</param>
public record MailAudienceDto(string Code, bool IsAllUsers = false, Guid? PlanId = null, List<Guid>? CompanyIds = null);

public record MailAudienceRequest(string Category, MailAudienceDto Audience);

/// <param name="UnsubscribedCount">Listeden çıktığı için gönderilmeyecek kişi.</param>
/// <param name="SampleCompanies">İlk birkaç şirketin adı.</param>
public record MailAudienceResponse(int CompanyCount, int RecipientCount, int UnsubscribedCount, IReadOnlyList<string> SampleCompanies);

public record MailAudienceMember(Guid UserId, Guid CompanyId, string CompanyName, string Email, string Name);

public record MailCampaignListRequest(int PageNumber = 1, int PageSize = 10, string? SearchTerm = null, string? Status = null);

public record MailCampaignResponse(
    Guid Id,
    string Name,
    string Category,
    MailContentDto Content,
    MailAudienceDto Audience,
    string Status,
    DateTime? ScheduledDate,
    DateTime? StartedDate,
    DateTime? CompletedDate,
    int TotalCount,
    int SentCount,
    int FailedCount,
    int SkippedCount,
    DateTime CreatedDate);

public record SaveMailCampaignRequest(Guid? Id, string Name, string Category, MailContentDto Content, MailAudienceDto Audience);

/// <param name="ScheduledDate">Boşsa hemen gönderilir.</param>
public record SendMailCampaignRequest(Guid Id, DateTime? ScheduledDate);

public record MailCampaignIdRequest(Guid Id);

// ── Gönderim geçmişi ──

public record MailDeliveryListRequest(
    int PageNumber = 1,
    int PageSize = 10,
    string? SearchTerm = null,
    string? Status = null,
    string? Category = null,
    Guid? CampaignId = null);

/// <param name="Source">Toplu gönderimin ya da hazır şablonun adı.</param>
public record MailDeliveryResponse(
    Guid Id,
    Guid? CompanyId,
    string? CompanyName,
    string Email,
    string? RecipientName,
    string Subject,
    string Category,
    string Source,
    string Status,
    string? ErrorMessage,
    DateTime CreatedDate,
    DateTime? SentDate);

// ── Listeden çıkma (giriş istemez) ──

/// <param name="Token">Maildeki bağlantının anahtarı (gönderimin kimliği).</param>
public record MailUnsubscribeRequest(Guid Token);

/// <param name="MaskedEmail">Adres açık yazılmaz: bağlantıyı bilen herkes sayfayı açabilir.</param>
public record MailUnsubscribeResponse(string MaskedEmail, bool IsUnsubscribed);

// ── Uygulamanın kendi mailleri ──

/// <param name="TemplateCode">MailTemplateCodes</param>
/// <param name="Variables">MailVariables; kullanıcı ve şirket adı kendiliğinden eklenir.</param>
/// <param name="DedupKey">Verilirse aynı anahtarla aynı kişiye ikinci mail yazılmaz.</param>
public record AccountMail(Guid CompanyId, string TemplateCode, IReadOnlyDictionary<string, string> Variables, string? DedupKey = null);

/// <summary>Şirketin yöneticilerine değil yalnız bu kullanıcıya giden mail (kayıt, şifre).</summary>
/// <param name="TemplateCode">MailTemplateCodes</param>
/// <param name="Variables">MailVariables; kullanıcı ve şirket adı kendiliğinden eklenir.</param>
/// <param name="DedupKey">Verilirse aynı anahtarla aynı kişiye ikinci mail yazılmaz.</param>
public record UserMail(Guid UserId, string TemplateCode, IReadOnlyDictionary<string, string> Variables, string? DedupKey = null);

/// <summary>
/// Şirketin seçilen kullanıcılarına giden uygulama bildirimi; her kullanıcıya ayrı mail yazılır. Şirketin günlük sınırı
/// (<see cref="MailingOptions.NotificationDailyLimit"/>) dolduysa yazılmaz.
/// </summary>
/// <param name="TemplateCode">MailTemplateCodes</param>
/// <param name="Variables">MailVariables; kullanıcı ve şirket adı kendiliğinden eklenir.</param>
/// <param name="ButtonUrl">Şablondaki düğmenin açacağı adres (bildirimin kaydı, ör. "/otp/claims/…").</param>
/// <param name="Repeat">Verilirse aynı haber süresi dolmadan aynı kişiye yeniden yazılmaz.</param>
public record CompanyUsersMail(
    Guid CompanyId,
    IReadOnlyCollection<Guid> UserIds,
    string TemplateCode,
    IReadOnlyDictionary<string, string> Variables,
    string ButtonUrl,
    MailRepeatRule? Repeat = null);

/// <param name="Key">Haberin konusu (ör. bildirim tipi + sohbet).</param>
public record MailRepeatRule(string Key, int Minutes);
