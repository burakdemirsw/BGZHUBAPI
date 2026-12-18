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

    /// <summary>
    /// Web Sitesi AI Asistanı'nın servislerine verilen, kaydedilmeyen sohbet oturumu (kimliği yazışmanın kimliğidir). Servislerin
    /// yazdığı ad, telefon ve doğrulama <see cref="SaveSession"/> ile <see cref="State"/>'e geri alınır.
    /// </summary>
    public StorefrontChatSession Session => _session ??= new StorefrontChatSession
    {
        Id = Request.Thread.ConversationId,
        CompanyId = Request.Thread.CompanyId,
        WidgetId = Request.Widget.Id,
        VisitorName = State.CustomerName ?? Request.Thread.CustomerName,
        VisitorPhone = State.CustomerPhone,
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
