namespace Application.DTOs.Auth;

/// <summary>Token'daki oturumun durumu.</summary>
public enum UserSessionState
{
    Active,

    /// <summary>Hesaba başka bir cihazdan girildi.</summary>
    Replaced,

    /// <summary>Şifre değişti; kullanıcı hiçbir cihazda yeniden giriş yapmadı.</summary>
    Closed
}
