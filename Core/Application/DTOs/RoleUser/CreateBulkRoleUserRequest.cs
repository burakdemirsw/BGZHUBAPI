using System;
using System.Collections.Generic;

namespace Application.DTOs.RoleUser;

/// <summary>
/// Toplu rol-kullanıcı ilişkisi oluşturma isteği.
/// </summary>
public record CreateBulkRoleUserRequest(List<CreateRoleUserRequest> RoleUsers);
