using System;
using System.Text.Json;
using Storefront.Persistance.Concretes.Services.Chat;

namespace Storefront.Persistance.Concretes.Services.SocialAssistant;

/// <summary>
/// Telefon (ya da e-posta adresi) kaydeden araçların ortak kuralı: mağaza aydınlatma metni onayı istiyorsa ve müşteri bu yazışmada
/// onaylamadıysa telefon / adres onaysız kaydedilmez. Araç onayı privacy_consent ile verir; onay yazışmanın durumuna bir kez yazılır.
/// </summary>
internal static class SocialAssistantConsent
{
    public const string Argument = "privacy_consent";
    public const string ArgumentDescription = "Müşteri aydınlatma metnini açıkça onayladıysa true.";

    /// <summary>Onay gerekiyorsa ve verilmediyse aracın döneceği hata; gerekmiyorsa null. contact: kaydedilen ("Telefonu", "E-posta adresini").</summary>
    public static string? Require(JsonElement args, SocialAssistantTurn turn, string contact = "Telefonu")
        => IsMissing(turn) && ReadBool(args, Argument) != true
            ? StorefrontToolJson.Serialize(new { error = $"{contact} kaydetmeden önce aydınlatma metnini ({turn.Widget.PrivacyNoticeUrl}) paylaşıp onayını al; onaylarsa {Argument} true ile yeniden çağır." })
            : null;

    /// <summary>Kayıt başarılı olduktan sonra: araç onay verdiyse yazışmaya yazılır.</summary>
    public static void Accept(JsonElement args, SocialAssistantTurn turn)
    {
        if (ReadBool(args, Argument) == true)
            turn.State.PrivacyConsentDate ??= DateTime.UtcNow;
    }

    /// <summary>Telefon istenmeden önce aydınlatma metni paylaşılmalı mı.</summary>
    public static bool IsMissing(SocialAssistantTurn turn)
        => turn.Setting.IsPrivacyConsentRequired && turn.Widget.PrivacyNoticeUrl is not null && turn.State.PrivacyConsentDate is null;

    /// <summary>Doğru / yanlış değeri; yazılmadıysa null.</summary>
    public static bool? ReadBool(JsonElement args, string name)
        => args.ValueKind == JsonValueKind.Object && args.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : null;
}
