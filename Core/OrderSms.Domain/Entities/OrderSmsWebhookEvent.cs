using System;
using Domain.Entities.Common;

namespace OrderSms.Domain.Entities;

/// <summary>
/// dbo.OrderSmsWebhookEvents — e-ticaret sitesinden gelen sipariş durumu bildirimi (Ticimax webhook). Bildirim önce
/// kaydedilir, istek hemen yanıtlanır; SMS kuyruktan işlenir. Kuyruk kaçırırsa ya da sipariş siteden okunamazsa arka plan
/// işi yeniden dener. Id, eklenti katmanındaki kaydın (dbo.ExtensionWebhookEvents) kimliğiyle aynıdır. SMS'in kendisi <see cref="OrderSmsMessage"/>'dadır; aynı sipariş + durum için SMS yine bir kez açılır.
/// </summary>
public class OrderSmsWebhookEvent : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>Bildirim geldiğinde ayarda seçili e-ticaret sitesi; yoksa null (bildirim işlenmez).</summary>
    public Guid? SourceCompanyExtensionId { get; set; }

    /// <summary>Bildirimi gönderen site (dbo.ExtensionDefinitions.Code, küçük harf), ör. ticimax.</summary>
    public string ProviderCode { get; set; } = string.Empty;

    public string OrderNumber { get; set; } = string.Empty;

    /// <summary>Sitedeki sipariş kimliği (Ticimax ID).</summary>
    public string? ExternalOrderId { get; set; }

    /// <summary>Bildirimdeki yeni sipariş durumu (dbo.OrderSmsProviderStatuses.StatusCode); SMS metni bununla seçilir.
    /// Yeni sipariş bildiriminde durum yoksa boş yazılır, işlenirken siteden okunup doldurulur.</summary>
    public string ProviderStatusCode { get; set; } = string.Empty;

    /// <summary>Bildirimin sipariş bilgisi (şifresiz), inceleme için.</summary>
    public string? Payload { get; set; }

    /// <summary><see cref="Constants.OrderSmsCodes.WebhookEventStatuses"/></summary>
    public byte StatusCode { get; set; }

    /// <summary>İşlemenin sonucu ya da nedeni (Türkçe), ör. "Bu sipariş durumu için SMS kapalı."</summary>
    public string? ResultMessage { get; set; }

    public int TryCount { get; set; }

    public DateTime? LastTryDate { get; set; }

    public DateTime? ProcessedDate { get; set; }

    /// <summary>Bildirimle açılan gönderim kaydı (dbo.OrderSmsMessages.Id).</summary>
    public Guid? OrderSmsMessageId { get; set; }
}
