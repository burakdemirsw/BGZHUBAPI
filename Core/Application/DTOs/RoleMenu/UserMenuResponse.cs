using System;

namespace Application.DTOs.RoleMenu;

/// <summary>
/// Kullanıcının erişebildiği menüleri temsil eder.
/// </summary>
public record UserMenuResponse(
    Guid MenuId,
    string Name,
    string Description,
    string Url,
    string Icon,
    int OrderIndex,
    Guid? ParentId);
