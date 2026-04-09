namespace Domain.Enums;

/// <summary>
/// UserSocialMediaAccountProperty tablosundaki Key alanı için sabit değerler.
/// Magic string kullanımını önler.
/// </summary>
public enum SocialMediaAccountPropertyKey
{
    /// <summary>
    /// Kullanıcı erişim token'ı (user access token).
    /// </summary>
    AccessToken,

    /// <summary>
    /// Facebook app-scoped kullanıcı ID'si (/me → id).
    /// </summary>
    FacebookAppScopedUserId,

    /// <summary>
    /// Facebook sayfa ID'si.
    /// </summary>
    FacebookPageId,

    /// <summary>
    /// Facebook sayfa adı.
    /// </summary>
    FacebookPageName,

    /// <summary>
    /// Facebook sayfa erişim token'ı (page access token).
    /// </summary>
    PageAccessToken,

    /// <summary>
    /// Instagram Business Account ID'si.
    /// </summary>
    InstagramBusinessAccountId,

    /// <summary>
    /// Instagram kullanıcı adı.
    /// </summary>
    InstagramUsername,

    /// <summary>
    /// Instagram hesap adı.
    /// </summary>
    InstagramName,

    /// <summary>
    /// Instagram profil fotoğrafı URL'si.
    /// </summary>
    InstagramProfilePictureUrl,

    /// <summary>
    /// Facebook sayfa webhook abonelik durumu (true/false).
    /// </summary>
    WebhookSubscribed,

    /// <summary>
    /// Facebook sayfa webhook abonelik alanları (messages,message_echoes,feed vb.).
    /// </summary>
    WebhookSubscribedFields
}
