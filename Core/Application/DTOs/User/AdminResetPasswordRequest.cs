namespace Application.DTOs.User;

/// <summary>Sistem Yöneticisi'nin bir kullanıcıya yeni şifre vermesi (mevcut şifre sorulmaz).</summary>
public record AdminResetPasswordRequest(string NewPassword);
