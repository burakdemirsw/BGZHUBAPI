using System;
using Domain.Entities.Common;
using Storefront.Domain.Constants;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.SocialAssistantSettings — Sosyal Medya AI Asistanı'nın şirket ayarı (şirkette tek kayıt). Asistan Instagram (ileride
/// WhatsApp) mesajlarına cevap yazar; ürün araçları Web Sitesi AI Asistanı ile ortaktır, ürünler <see cref="CompanyExtensionId"/>
/// sitesinden okunur. Kanal başına AI açık / kapalı <see cref="SocialAssistantChannel"/>'dadır.
/// </summary>
public class SocialAssistantSetting : BaseEntity
{
    public Guid CompanyId { get; set; }
    /// <summary>Ürünlerin okunduğu site (Ticimax / ikas / Shopify eklentisi); boşsa asistan ürün göstermez, Bilgi Bankası'ndan cevaplar.</summary>
    public Guid? CompanyExtensionId { get; set; }
    /// <summary>Sitenin alan adı (www'siz); ürün bağlantıları bununla tamamlanır. Boşsa Web Sitesi AI Asistanı'nın alan adı kullanılır.</summary>
    public string? SiteDomain { get; set; }
    /// <summary>Firmanın ne yaptığı (<see cref="StorefrontCodes.AssistantModes"/>); ürün satmayan firmada ürün araçları verilmez.</summary>
    public string AssistantMode { get; set; } = StorefrontCodes.AssistantModes.Sales;
    /// <summary>Web Sitesi AI Asistanı'nın Bilgi Bankası da okunur (varsayılan açık): iki asistana aynı bilgileri yeniden yazmak gerekmez.</summary>
    public bool IsStorefrontKnowledgeShared { get; set; } = true;
    /// <summary>Kritik stok: her varyantın satılmayan son adetleri (Web Sitesi AI Asistanı'ndaki gibi).</summary>
    public int CriticalStock { get; set; }
    /// <summary>Asistanın her cevabının sonuna eklenen kelime, cümle ya da emoji; boşsa eklenmez.</summary>
    public string? MessageFooter { get; set; }
    /// <summary>Bir konuşmada yapay zekâya harcanabilecek en fazla tutar (TL); dolunca asistan o konuşmaya yazmaz. Boşsa sınır yoktur.</summary>
    public decimal? MaxAiCostPerChat { get; set; }
    /// <summary>Müşteri fotoğraf gönderirse mağazada benzeyen ürünler aranır (varsayılan açık).</summary>
    public bool IsPhotoEnabled { get; set; } = true;
    /// <summary>Müşterinin sesli mesajı yazıya dökülüp cevaplanır (varsayılan açık).</summary>
    public bool IsVoiceEnabled { get; set; } = true;
    /// <summary>Mağazanın sitesinde tanımladığı kombinler önerilir (varsayılan kapalı; Ticimax).</summary>
    public bool IsCombinationEnabled { get; set; }
    /// <summary>Asistan çözemediği konuda ya da müşteri yetkili isteyince konuşmayı temsilciye bırakır ve bildirim gönderir (varsayılan açık).</summary>
    public bool IsOperatorRequestEnabled { get; set; } = true;
    /// <summary>Müşterinin son mesajından sonra kaç saniye beklenip cevap yazılacağı (art arda mesajlar tek cevapla yanıtlanır).</summary>
    public int ReplyDelaySeconds { get; set; } = SocialAssistantCodes.DefaultReplyDelaySeconds;
    /// <summary>Müşteri temsilcisi mesai saatleri müşteriye söylensin (Web Sitesi AI Asistanı'ndaki gibi).</summary>
    public bool IsWorkingHoursEnabled { get; set; }
    /// <summary>Açık günler ve saatleri (JSON; gün 1 Pazartesi ... 7 Pazar, Türkiye saati).</summary>
    public string? WorkingHoursJson { get; set; }
    /// <summary>Mesai dışında temsilci isteyen müşteriye söylenen metin; boşsa hazır metin.</summary>
    public string? OutOfHoursMessage { get; set; }
    /// <summary>Asistanın müşteriye bağlantısını verebileceği sayfalar (JSON, yönlendirmeler); boşsa yalnız sipariş takip.</summary>
    public string? ShortcutsJson { get; set; }
    public Guid? LastUpdatedUserId { get; set; }
}
