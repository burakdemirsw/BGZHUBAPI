using System;
using System.Collections.Generic;

namespace Application.DTOs.RoleUser;

/// <summary>
/// Toplu rol-kullanıcı oluşturma işleminin sonucu.
/// </summary>
public record BulkRoleUserResponse(
    int TotalRequested,
    int SuccessCount,
    int FailedCount,
    List<RoleUserResponse> CreatedItems,
    List<string> Errors);
