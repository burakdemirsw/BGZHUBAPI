using System;

namespace Application.DTOs.User;

/// <summary>
/// Sistem Yöneticisi'nin seçtiği şirkete kullanıcı eklemesi (Şirketler → şirket detayı). Şirket istekte gelir; uç
/// yalnız Sistem Yöneticisi'ne açıktır. Personelin kendi şirketine eklemesi <see cref="CreateUserRequest"/> ile yapılır.
/// </summary>
public record AdminCreateUserRequest(
    Guid CompanyId,
    string Name,
    string LastName,
    string Email,
    string Password,
    string Gender,
    string? PhotoUrl = null,
    string? PhoneNumber = null);
