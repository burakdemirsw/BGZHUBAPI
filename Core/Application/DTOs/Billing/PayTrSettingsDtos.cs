#nullable enable

using System;

namespace Application.DTOs.Billing;

/// <summary>Kartla ödeme ayarları; parola ve gizli anahtar dönmez, yalnız kayıtlı olup olmadıkları (HasSecrets) bildirilir.</summary>
public record PayTrSettingsResponse(
    string MerchantId,
    bool HasSecrets,
    bool IsTestMode,
    bool IsActive,
    DateTime? UpdatedDate);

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
