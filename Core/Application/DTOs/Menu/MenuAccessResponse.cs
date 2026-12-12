namespace Application.DTOs.Menu;

/// <summary>
/// Oturumdaki kullanıcı yan menüyü düzenleyebilir mi (yalnız Sistem Yöneticisi).
/// </summary>
public record MenuAccessResponse(bool CanManage);
