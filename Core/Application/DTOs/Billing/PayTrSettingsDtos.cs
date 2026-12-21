#nullable enable

using System;
using System.Collections.Generic;

namespace Application.DTOs.Billing;

/// <summary>Kartla ödeme ayarları; parola ve gizli anahtar dönmez, yalnız kayıtlı olup olmadıkları (HasSecrets) bildirilir.</summary>
/// <param name="IsSimulationMode">Deneme ortamı (PayTR olmadan ödeme) açık mı.</param>
/// <param name="SimulationEmails">Deneme ortamını kullanacak kullanıcıların e-postaları.</param>
/// <param name="IsAutoRenewEnabled">Kart saklama ve otomatik yenileme açık mı (PayTR yetkisi verildikten sonra açılır).</param>
public record PayTrSettingsResponse(
    string MerchantId,
    bool HasSecrets,
    bool IsTestMode,
    bool IsActive,
    DateTime? UpdatedDate,
    bool IsSimulationMode,
    IReadOnlyList<string> SimulationEmails,
    bool IsAutoRenewEnabled = false);

/// <summary>Boş gelen parola / gizli anahtar değişmez; mağaza numarası değiştiyse ikisi de gönderilir.</summary>
public record SavePayTrSettingsRequest(
    string MerchantId,
    string? MerchantKey,
    string? MerchantSalt,
    bool IsTestMode,
    bool IsActive)
{
    /// <summary>Anahtarlar loga yazılmasın.</summary>
    public override string ToString() => $"PayTR {MerchantId}";
}

/// <summary>Kart saklama ve otomatik yenilemeyi açar / kapatır.</summary>
public record SaveAutoRenewSettingRequest(bool IsEnabled);

/// <summary>Deneme ortamı: PayTR'ye gidilmeden ödemenin sonucu ekranda seçilir; yalnız listedeki e-postalar kullanır.</summary>
public record SavePaymentSimulationRequest(bool IsEnabled, IReadOnlyList<string>? Emails);
