namespace Application.DTOs.RoleUser;

/// <summary>
/// Kodda yetki kontrolü için kullanılan rol adları (dbo.Roles.RoleDescription ile birebir). Rol yeniden adlandırılırsa
/// buradaki ad da değiştirilmelidir; eşleşmeyen ad yetkiyi kapatır (kimse işlemi yapamaz).
/// </summary>
public static class RoleNames
{
    /// <summary>Sistem geneli ayarları (arka plan işleri vb.) değiştirebilen rol.</summary>
    public const string SystemAdmin = "Sistem Yöneticisi";

    /// <summary>
    /// Yeni açılan her kullanıcıya (şirketin ilk kullanıcısı da alt kullanıcıları da) verilen rol: şirketin bütün
    /// uygulamalarının menülerini ve şirket ayarlarını görür.
    /// </summary>
    public const string CompanyAdmin = "Şirket Yöneticisi";
}
