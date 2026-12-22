using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Services;
using Storefront.Application.DTOs.Catalog;
using Storefront.Application.DTOs.Widget;
using Storefront.Domain.Entities;
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Bir cevabın durumu: okunan ürünler, gösterilecek kartlar, yetkiliye bırakma ve yazışmada öğrenilenler. <see cref="State"/>'teki
/// değişiklikleri (ad, telefon, izin, doğrulama) cevaptan sonra çalıştıran kaydeder.
/// </summary>
internal sealed class SocialAssistantTurn(SocialAssistantRequest request) : IStorefrontProductTurn
{
    private StorefrontChatSession? _session;

    public SocialAssistantRequest Request { get; } = request;
    public StorefrontWidget Widget => Request.Widget;
    public SocialAssistantSetting Setting => Request.Setting;
    public SocialAssistantConversation State => Request.State;
    public bool HasProducts { get; set; }
    public bool CanCombine { get; set; }
    public IReadOnlyDictionary<string, StorefrontShortcutSetting> Links { get; set; } = new Dictionary<string, StorefrontShortcutSetting>();
    public IReadOnlyList<string> ComplaintTypes { get; set; } = [];
    public IReadOnlyList<KnowledgeBasePromptEntry> KnowledgeOverflow { get; set; } = [];
    public List<SocialProductCard> Cards { get; } = [];
    public HashSet<string> ShownProductIds { get; } = new(StringComparer.Ordinal);
    public string? OperatorReason { get; set; }
    public Dictionary<string, StorefrontCatalogProductModel?> Products { get; } = new(StringComparer.Ordinal);

    /// <summary>Asistan müşteriden ad / telefon isteyebilecek bir iş için araç aldı (talep, iletişim, sipariş işlemleri).</summary>
    public bool MayAskContact { get; set; }

    /// <summary>Asistan siparişe bakabiliyor (iade / değişim, iptal); siparişi soran sipariş takip sayfasına gönderilmez.</summary>
    public bool HasOrderTools { get; set; }

    /// <summary>Cevaptan sonra müşteriye puan düğmeleri gönderilecek.</summary>
    public bool AskRating { get; set; }

    /// <summary>Sohbetten sipariş bu cevapta açık: asistan sepete ekler, siparişi mesajlaşarak alır.</summary>
    public bool HasCheckout { get; set; }

    /// <summary>
    /// Siparişin son adımının mesajı (sepete eklendi, ödeme yöntemi, kod, özet, sonuç…). Metni sunucu yazar (tutar ve adres modelden
    /// geçmez); cevaptan sonra gidip gitmeyeceğini <see cref="Sends"/> söyler.
    /// </summary>
    public SocialOrderPrompt? CheckoutPrompt { get; set; }

    /// <summary>Sipariş işleminin müşteriye söylenebilecek hatası (stok, kod hatalı…); düğmeyle gelinen adımda müşteriye yazılır.</summary>
    public string? CheckoutError { get; set; }

    /// <summary>Bu cevapta gösterilen ürün kartları (sepete ekle düğmeleri için).</summary>
    public List<SocialCardProduct> CardProducts { get; } = [];

    /// <summary>
    /// Adımın mesajı AI'lı cevaptan sonra gider mi: özet ve sonuç her zaman; seçimli adım "Sipariş adımlarında seçim düğmeleri" açıkken
    /// (soruyu ve seçenekleri sunucu yazar, AI yazmaz); yazarak cevaplanan adımı AI sorar.
    /// </summary>
    public bool Sends(SocialOrderPrompt prompt) => prompt.Kind switch
    {
        SocialPromptKind.Server => true,
        SocialPromptKind.OrderChoice => Setting.IsOrderButtonsEnabled,
        SocialPromptKind.CartChoice => Setting.IsAddToCartButtonsEnabled,
        _ => false,
    };

    /// <summary>
    /// Kod gönderilmeden doğrulanmış sayılan numara (5xxxxxxxxx): müşterinin WhatsApp numarası, "WhatsApp numarası doğrulanmış sayılsın"
    /// açıkken. Kanal numara vermiyorsa (Instagram) ya da ayar kapalıysa null.
    /// </summary>
    public string? TrustedPhone => Setting.IsChannelPhoneVerified ? Request.Thread.ChannelPhone : null;

    /// <summary>
    /// Müşterinin verdiği numara <see cref="TrustedPhone"/> ise oturumda doğrulanmış olur (kod gönderilmez). Önce başka numara
    /// doğrulandıysa da geçerlidir: müşteri WhatsApp numarasına dönebilir. Başka numarada bir şey yapmaz (ona kod gider).
    /// </summary>
    public void TrustPhone(string? phone)
    {
        if (TrustedPhone is { } trusted && StorefrontContactRules.TryNormalizeMobile(phone) == trusted)
            MarkVerified(Session, trusted);
    }

    private static void MarkVerified(StorefrontChatSession session, string phone)
    {
        // Her mesajda yeniden doğrulanmış sayılır: iade / iptal "az önce doğrulandı" şartını da geçer.
        session.VerifiedPhone = phone;
        session.PhoneVerifiedDate = DateTime.UtcNow;
    }

    /// <summary>Oturum veritabanındaki kayıttır (sepet ve sipariş ona bağlıdır); <see cref="UseStoredSession"/>.</summary>
    public bool HasStoredSession { get; private set; }

    /// <summary>
    /// Web Sitesi AI Asistanı'nın servislerine verilen sohbet oturumu (kimliği yazışmanın kimliğidir). Sohbetten sipariş yoksa
    /// kaydedilmez; varsa veritabanındaki kayıttır (<see cref="UseStoredSession"/>). Servislerin yazdığı ad, telefon ve doğrulama
    /// <see cref="SaveSession"/> ile <see cref="State"/>'e geri alınır. Kanalın bildiği numara (WhatsApp) müşterinin telefonu sayılır
    /// (sitedeki üyeliği onunla bulunur); <see cref="TrustedPhone"/> varsa ve başka numara doğrulanmadıysa doğrulanmış da sayılır.
    /// </summary>
    public StorefrontChatSession Session => _session ??= CreateSession();

    private StorefrontChatSession CreateSession()
    {
        var session = NewSession();
        if (TrustedPhone is { } trusted && (session.VerifiedPhone is null || session.VerifiedPhone == trusted))
            MarkVerified(session, trusted);
        return session;
    }

    private StorefrontChatSession NewSession() => new()
    {
        Id = Request.Thread.ConversationId,
        CompanyId = Request.Thread.CompanyId,
        WidgetId = Request.Widget.Id,
        VisitorName = State.CustomerName ?? Request.Thread.CustomerName,
        VisitorPhone = State.CustomerPhone ?? Request.Thread.ChannelPhone,
        VerifiedPhone = State.VerifiedPhone,
        PhoneVerifiedDate = State.PhoneVerifiedDate,
        PhoneCodeHash = State.PhoneCodeHash,
        PhoneCodePhone = State.PhoneCodePhone,
        PhoneCodeExpireDate = State.PhoneCodeExpireDate,
        PhoneCodeAttemptCount = State.PhoneCodeAttemptCount,
        PhoneCodeSentCount = State.PhoneCodeSentCount,
        OrderLookupFailCount = State.OrderLookupFailCount,
        CreatedDate = State.CreatedDate,
        UpdatedDate = DateTime.UtcNow,
    };

    /// <summary>
    /// Oturum veritabanındaki kayıt olur (sepet, müşteri ve sipariş ona bağlıdır; müşteri kayıtta kalır). Ad, telefon ve doğrulama
    /// yazışmanın durumundadır, kayda oradan (bu cevapta değiştiyse oturumdan) yazılır.
    /// </summary>
    public void UseStoredSession(StorefrontChatSession stored)
    {
        var current = Session;
        stored.VisitorName = current.VisitorName;
        stored.VisitorPhone = current.VisitorPhone;
        stored.VerifiedPhone = current.VerifiedPhone;
        stored.PhoneVerifiedDate = current.PhoneVerifiedDate;
        stored.PhoneCodeHash = current.PhoneCodeHash;
        stored.PhoneCodePhone = current.PhoneCodePhone;
        stored.PhoneCodeExpireDate = current.PhoneCodeExpireDate;
        stored.PhoneCodeAttemptCount = current.PhoneCodeAttemptCount;
        stored.PhoneCodeSentCount = current.PhoneCodeSentCount;
        stored.OrderLookupFailCount = current.OrderLookupFailCount;
        _session = stored;
        HasStoredSession = true;
    }

    /// <summary>Servislerin oturuma yazdıkları yazışmanın durumuna alınır (oturum hiç kullanılmadıysa bir şey yapmaz).</summary>
    public void SaveSession()
    {
        if (_session is not { } session)
            return;

        if (State.CustomerName is null && session.VisitorName is { } name && name != Request.Thread.CustomerName)
            State.CustomerName = name;
        State.CustomerPhone ??= session.VisitorPhone;
        State.VerifiedPhone = session.VerifiedPhone;
        State.PhoneVerifiedDate = session.PhoneVerifiedDate;
        State.PhoneCodeHash = session.PhoneCodeHash;
        State.PhoneCodePhone = session.PhoneCodePhone;
        State.PhoneCodeExpireDate = session.PhoneCodeExpireDate;
        State.PhoneCodeAttemptCount = session.PhoneCodeAttemptCount;
        State.PhoneCodeSentCount = session.PhoneCodeSentCount;
        State.OrderLookupFailCount = session.OrderLookupFailCount;
    }
}

/// <summary>
/// Cevaptan sonra giden mesaj; Options doluysa altında hızlı cevap düğmeleri durur (gönderilemezse yalnız metin gider). Step: siparişin
/// beklediği adım; düğmelerle birlikte yazışmanın durumuna yazılır (müşterinin seçimi onunla bulunur).
/// </summary>
internal sealed record SocialFollowUp(string Text, IReadOnlyList<SocialQuickReply> Options, string? Step = null);

/// <summary>
/// Asistanın bir özellik grubunun araçları (müşteri bilgileri, satış araçları, sipariş işlemleri). Her cevapta önce
/// <see cref="PrepareAsync"/> çağrılır (özellik bu konuşmada kullanılabilir mi), sonra talimat ve araçlar eklenir. Kapalı özellik
/// talimata da araçlara da girmez.
/// </summary>
internal interface ISocialAssistantTools
{
    Task PrepareAsync(SocialAssistantTurn turn, CancellationToken cancellationToken);

    void AppendRules(StringBuilder builder, SocialAssistantTurn turn);

    IEnumerable<OpenAiTool> BuildTools(SocialAssistantTurn turn);

    /// <summary>Araç bu gruptaysa çıktısı; değilse null.</summary>
    Task<string?> TryExecuteAsync(string name, JsonElement args, SocialAssistantTurn turn, CancellationToken cancellationToken);
}
