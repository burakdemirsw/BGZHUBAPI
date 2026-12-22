using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Domain.Exceptions;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Persistance.Concretes.Services.Chat;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Müşteriyle ilgili araçlar: talep toplama (kayıt Web Sitesi AI Asistanı'nın Talepler'ine düşer), iletişim bilgisi (telefon,
/// aydınlatma metni onayı, kampanya SMS izni) ve konuşma sonunda puan. Form olmadığından bilgiler mesajla sorulur; aydınlatma metni
/// onayı istenmişse telefon onaysız kaydedilmez.
/// </summary>
internal sealed class SocialAssistantCustomerTools(IStorefrontLeadService leadService) : ISocialAssistantTools
{
    private const string SaveLeadTool = "save_lead";
    private const string SaveContactTool = "save_contact";
    private const string AskRatingTool = "ask_rating";

    /// <inheritdoc />
    public Task PrepareAsync(SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        if (turn.Setting.IsLeadEnabled || turn.Setting.IsPhoneAsked)
            turn.MayAskContact = true;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public void AppendRules(StringBuilder builder, SocialAssistantTurn turn)
    {
        var (setting, state) = (turn.Setting, turn.State);
        if (setting.IsLeadEnabled)
        {
            builder.AppendLine();
            builder.AppendLine("TALEP ALMA");
            builder.AppendLine($"- Müşteri teklif, özel fiyat çalışması, randevu, demo, toplantı, keşif ya da geri aranmak isterse ne istediğini anla (belli değilse bir kısa soru sor), adını soyadını ve cep telefonunu iste; yazınca {SaveLeadTool} ile kaydet. E-posta, uygun zaman ve açıklama isteğe bağlıdır, yazarsa ekle.");
            builder.AppendLine($"- Talep yalnız {SaveLeadTool} \"saved\" dönünce kaydedilir: ondan önce \"talebinizi aldım\" deme. Aynı konu için yeniden kaydetme.");
            if (turn.Request.Thread.ChannelPhone is not null)
                builder.AppendLine($"- Müşteri WhatsApp'tan yazıyor, numarası bellidir: telefonunu isteme, {SaveLeadTool}'da phone'u boş bırak (WhatsApp numarası kaydedilir). Başka numara verirse onu yaz.");
            builder.AppendLine("- Randevu kesinleştiremezsin: uygun zaman tercihtir, ekip dönüşünde netleşir. Ne zaman aranacağına söz verme.");
            if (setting.IsOperatorRequestEnabled)
                builder.AppendLine("- Çözemediğin soru, şikâyet ya da süren bir işteki sorun için talep kaydetme; onun yolu yetkiliye bırakmaktır.");
        }

        if (setting.IsPhoneAsked || setting.IsLeadEnabled)
        {
            builder.AppendLine();
            builder.AppendLine("MÜŞTERİ BİLGİLERİ");
            // WhatsApp'ta numara bellidir (mesajı yazan numara): sorulmaz.
            var phone = state.CustomerPhone ?? state.VerifiedPhone ?? turn.Request.Thread.ChannelPhone;
            if (phone is not null)
                builder.AppendLine("- Müşterinin telefonu kayıtlı; yeniden isteme.");
            else if (setting.IsPhoneAsked)
                builder.AppendLine($"- Müşterinin ilk sorusunu cevapladığın mesajın sonunda bir kez, gerektiğinde ekibin ulaşabilmesi için telefon numarasını bırakmak isteyip istemediğini nazikçe sor. Zorunlu değildir; geçmişte sorduysan ya da istemezse yeniden sorma. Yazarsa {SaveContactTool} ile kaydet.");
            builder.AppendLine("- Telefon Türkiye cep telefonudur (05XX XXX XX XX). Araç numarayı geçersiz bulursa müşteriden düzeltmesini iste.");
            if (SocialAssistantConsent.IsMissing(turn) && turn.Widget.PrivacyNoticeUrl is { } privacyUrl)
                builder.AppendLine($"- Telefonu kaydetmeden önce aydınlatma metnini paylaş ({privacyUrl}) ve onaylayıp onaylamadığını sor. Yalnız açıkça onaylarsa araca privacy_consent true ver; onaylamazsa telefonu kaydetme.");
            if (setting.IsAdvertSmsConsentAsked && state.AdvertSmsConsentDate is null)
                builder.AppendLine($"- Telefonunu veren müşteriye kampanya ve indirimlerden SMS ile haberdar olmak isteyip istemediğini bir kez sor; açıkça evet derse {SaveContactTool} ile advert_sms_consent true kaydet. Hayır derse ya da cevap vermezse yeniden sorma.");
        }

        if (CanAskRating(turn))
        {
            builder.AppendLine();
            builder.AppendLine("PUAN");
            builder.AppendLine($"- Müşterinin işi çözülüp konuşma bitiyorsa (teşekkür ediyor, vedalaşıyor, başka sorusu kalmadı) {AskRatingTool} kullan: puan düğmeleri cevabından sonra kendiliğinden gider, cevabında puan isteyen cümle yazma. Konuşma sürerken, yetkiliye bıraktığında ya da müşteri bir sorundan yakınırken kullanma.");
        }
    }

    /// <inheritdoc />
    public IEnumerable<OpenAiTool> BuildTools(SocialAssistantTurn turn)
    {
        if (turn.Setting.IsLeadEnabled)
            yield return SaveLeadDefinition;
        if (turn.Setting.IsPhoneAsked || turn.Setting.IsLeadEnabled)
            yield return SaveContactDefinition;
        if (CanAskRating(turn))
            yield return AskRatingDefinition;
    }

    /// <inheritdoc />
    public async Task<string?> TryExecuteAsync(string name, JsonElement args, SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        switch (name)
        {
            case SaveLeadTool when turn.Setting.IsLeadEnabled:
                return await SaveLeadAsync(args, turn, cancellationToken);
            case SaveContactTool when turn.Setting.IsPhoneAsked || turn.Setting.IsLeadEnabled:
                return SaveContact(args, turn);
            case AskRatingTool when CanAskRating(turn):
                turn.AskRating = true;
                return StorefrontToolJson.Serialize(new { status = "will_ask", note = "Puan düğmeleri cevabından sonra gidecek. Kısa bir teşekkür ve iyi dilekle bitir; puan isteyen cümle yazma." });
            default:
                return null;
        }
    }

    /// <summary>Puan açık ve bu konuşmada yakın zamanda sorulmadı (sorulduysa ve cevap gelmediyse de yeniden sorulmaz).</summary>
    private static bool CanAskRating(SocialAssistantTurn turn)
        => turn.Setting.IsRatingEnabled
           && (turn.State.RatingAskedDate is not { } asked || asked < DateTime.UtcNow.AddDays(-SocialAssistantCodes.RatingRepeatDays));

    /// <summary>
    /// Talep Web Sitesi AI Asistanı'nın servisiyle kaydedilir (Talepler, bildirim, konuşma başına sınır aynıdır); kaydın sohbeti bu
    /// yazışmadır, Talepler'deki "Sohbeti Aç" Sohbetler'de yazışmayı açar.
    /// </summary>
    private async Task<string> SaveLeadAsync(JsonElement args, SocialAssistantTurn turn, CancellationToken cancellationToken)
    {
        if (SocialAssistantConsent.Require(args, turn) is { } consentError)
            return consentError;

        try
        {
            var lead = new StorefrontLeadInput(
                StorefrontToolJson.GetString(args, "full_name"),
                StorefrontToolJson.GetString(args, "email"),
                StorefrontToolJson.GetString(args, "message"),
                StorefrontToolJson.GetString(args, "preferred_time"),
                StorefrontToolJson.GetString(args, "topic"));
            var request = new StorefrontChatActionRequest(
                string.Empty, string.Empty, StorefrontCodes.ChatActions.CreateLead,
                Phone: StorefrontToolJson.GetString(args, "phone"), Lead: lead);
            var result = await leadService.HandleAsync(turn.Widget, turn.Session, request, new StorefrontClientContext(null, null, null), cancellationToken);
            SocialAssistantConsent.Accept(args, turn);
            return StorefrontToolJson.Serialize(new { status = "saved", note = result.Text });
        }
        catch (AppException ex)
        {
            return StorefrontToolJson.Serialize(new { error = ex.Message });
        }
    }

    /// <summary>Ad, telefon ve izinler yazışmanın durumuna yazılır (cevaptan sonra kaydedilir); Sohbetler'de konuşmanın yanında görünür.</summary>
    private static string SaveContact(JsonElement args, SocialAssistantTurn turn)
    {
        var state = turn.State;
        var phoneText = StorefrontToolJson.GetString(args, "phone");
        string? phone = null;
        if (!string.IsNullOrWhiteSpace(phoneText))
        {
            phone = StorefrontContactRules.TryNormalizeMobile(phoneText);
            if (phone is null)
                return StorefrontToolJson.Serialize(new { error = "Telefon geçersiz: Türkiye cep telefonu olmalı (05XX XXX XX XX)." });
            if (SocialAssistantConsent.Require(args, turn) is { } consentError)
                return consentError;
        }

        var name = StorefrontContactRules.OptionalFullName(StorefrontToolJson.GetString(args, "full_name"));
        if (name is not null)
            state.CustomerName = name;
        if (phone is not null)
        {
            state.CustomerPhone = phone;
            turn.Session.VisitorPhone = phone;
            SocialAssistantConsent.Accept(args, turn);
        }

        if (turn.Setting.IsAdvertSmsConsentAsked && SocialAssistantConsent.ReadBool(args, "advert_sms_consent") is { } advert)
        {
            if (advert && (state.CustomerPhone ?? state.VerifiedPhone) is null)
                return StorefrontToolJson.Serialize(new { error = "Kampanya SMS izni için önce telefonu kaydet." });
            state.AdvertSmsConsentDate = advert ? DateTime.UtcNow : null;
        }

        return StorefrontToolJson.Serialize(new { status = "saved" });
    }

    private static readonly OpenAiTool SaveLeadDefinition = new()
    {
        Name = SaveLeadTool,
        Description = "Teklif, randevu, demo, görüşme ya da geri aranma talebini kaydeder; ekip Talepler ekranından müşteriye döner.",
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["topic"] = new() { Type = "string", Description = "Ne istediği, ekibin konuşmayı okumadan anlayacağı kısa başlık (örn. \"Düğün için toplu sipariş teklifi\"). Ad, telefon yazma." },
                ["full_name"] = new() { Type = "string", Description = "Müşterinin yazdığı adı soyadı." },
                ["phone"] = new() { Type = "string", Description = "Müşterinin yazdığı cep telefonu; telefonu kayıtlıysa boş bırakılabilir." },
                ["email"] = new() { Type = "string", Description = "Müşteri yazdıysa e-posta adresi." },
                ["message"] = new() { Type = "string", Description = "Müşterinin isteğinin ayrıntısı (adet, ölçü, bütçe vb.), yazdıysa." },
                ["preferred_time"] = new() { Type = "string", Description = "Aranmak / görüşmek istediği zaman, yazdıysa (örn. \"hafta içi öğleden sonra\")." },
                [SocialAssistantConsent.Argument] = new() { Type = "boolean", Description = SocialAssistantConsent.ArgumentDescription },
            },
            Required = ["topic", "full_name"],
        },
    };

    private static readonly OpenAiTool SaveContactDefinition = new()
    {
        Name = SaveContactTool,
        Description = "Müşterinin yazdığı adı, cep telefonunu ve kampanya SMS iznini kaydeder (Sohbetler'de konuşmanın yanında görünür). Talep için save_lead kullan.",
        Parameters = new OpenAiFunctionParameters
        {
            Properties = new Dictionary<string, OpenAiPropertyDefinition>
            {
                ["full_name"] = new() { Type = "string", Description = "Müşterinin yazdığı adı soyadı." },
                ["phone"] = new() { Type = "string", Description = "Müşterinin yazdığı cep telefonu." },
                [SocialAssistantConsent.Argument] = new() { Type = "boolean", Description = SocialAssistantConsent.ArgumentDescription },
                ["advert_sms_consent"] = new() { Type = "boolean", Description = "Müşteri kampanya SMS'i istediğini açıkça söylediyse true, istemediğini söylediyse false." },
            },
        },
    };

    private static readonly OpenAiTool AskRatingDefinition = new()
    {
        Name = AskRatingTool,
        Description = "Konuşma bittiğinde müşteriye puan düğmelerini gönderir (cevabından sonra). Konuşmada bir kez kullanılır.",
        Parameters = new OpenAiFunctionParameters { Properties = new Dictionary<string, OpenAiPropertyDefinition>() },
    };
}
