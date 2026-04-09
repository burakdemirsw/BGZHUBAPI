using System;

namespace Application.DTOs.CloudinarySetting;

public record CloudinarySettingResponse(
    Guid Id,
    string CloudName,
    string ApiKey,
    string ApiSecret,
    bool IsActive,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateCloudinarySettingRequest(
    string CloudName,
    string ApiKey,
    string ApiSecret,
    bool IsActive);

public record UpdateCloudinarySettingRequest(
    string CloudName,
    string ApiKey,
    string ApiSecret,
    bool IsActive,
    bool IsBlocked);
