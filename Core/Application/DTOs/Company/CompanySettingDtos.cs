using System;

namespace Application.DTOs.Company;

public record CompanySettingResponse(
    Guid Id,
    Guid CompanyId,
    bool IsTwoFactorAuthEnabled,
    bool IsAutoReplyEnabled,
    bool IsUseWorkHours,
    TimeSpan? WorkHoursStart,
    TimeSpan? WorkHoursEnd,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateCompanySettingRequest(
    Guid CompanyId,
    bool IsTwoFactorAuthEnabled,
    bool IsAutoReplyEnabled,
    bool IsUseWorkHours,
    TimeSpan? WorkHoursStart,
    TimeSpan? WorkHoursEnd);

public record UpdateCompanySettingRequest(
    bool IsTwoFactorAuthEnabled,
    bool IsAutoReplyEnabled,
    bool IsUseWorkHours,
    TimeSpan? WorkHoursStart,
    TimeSpan? WorkHoursEnd);
