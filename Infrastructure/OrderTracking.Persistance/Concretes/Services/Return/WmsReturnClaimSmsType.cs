using Wms.Domain.Enums;

namespace OrderTracking.Persistance.Concretes.Services.Return
{
    /// <summary>
    /// Şirketin Ayarlar'dan açıp kapattığı iade talebi SMS'i: metninin ve anahtarının ayarı, metin yazılmadıysa kullanılan metin.
    /// Anahtar hiç kaydedilmediyse SMS açıktır.
    /// </summary>
    internal sealed record WmsReturnClaimSmsType(string TemplateKey, string EnabledKey, string DefaultTemplate)
    {
        /// <summary>Müşteri talep açınca.</summary>
        public static readonly WmsReturnClaimSmsType Created = new(
            WmsOrderTrackingSettingKeys.ReturnClaimCreatedSmsTemplate,
            WmsOrderTrackingSettingKeys.ReturnClaimCreatedSmsEnabled,
            WmsReturnClaimSmsDefaults.Created);

        /// <summary>Talep onaylanınca (personel ya da otomatik onay kuralı).</summary>
        public static readonly WmsReturnClaimSmsType Approved = new(
            WmsOrderTrackingSettingKeys.ReturnClaimApprovedSmsTemplate,
            WmsOrderTrackingSettingKeys.ReturnClaimApprovedSmsEnabled,
            WmsReturnClaimSmsDefaults.Approved);

        /// <summary>Talep reddedilince.</summary>
        public static readonly WmsReturnClaimSmsType Rejected = new(
            WmsOrderTrackingSettingKeys.ReturnClaimRejectedSmsTemplate,
            WmsOrderTrackingSettingKeys.ReturnClaimRejectedSmsEnabled,
            WmsReturnClaimSmsDefaults.Rejected);
    }
}
