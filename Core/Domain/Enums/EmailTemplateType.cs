namespace Domain.Enums;

/// <summary>
/// E-posta şablon türlerini tanımlar.
/// Her değer ProgramData/SellenticAI/EmailTemplates altındaki bir .txt dosyasına karşılık gelir.
/// </summary>
public enum EmailTemplateType
{
    /// <summary>Yeni kullanıcı kayıt hoş geldin maili.</summary>
    Register = 1,

    /// <summary>Ticimax üzerinden yeni sipariş alındı bildirimi.</summary>
    OrderReceived = 2,

    /// <summary>Kullanıcı talebi alındı bildirimi.</summary>
    RequestReceived = 3,

    /// <summary>Yeni bir sosyal medya hesabı bağlandı bildirimi.</summary>
    SocialMediaConnected = 4,

    /// <summary>Yeni bir entegrasyon hesabı bağlandı bildirimi.</summary>
    IntegrationConnected = 5,

    /// <summary>Abonelik değiştirildi bildirimi.</summary>
    SubsChanged = 6,

    /// <summary>Abonelik iptal edildi bildirimi.</summary>
    SubsCancelled = 7,

    /// <summary>Ödeme başarıyla alındı bildirimi.</summary>
    PaymentReceived = 8,

    /// <summary>Kullanıcı e-posta onay maili.</summary>
    MailConfirm = 9
}
