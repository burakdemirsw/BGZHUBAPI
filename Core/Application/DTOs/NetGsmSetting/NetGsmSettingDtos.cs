using System;

namespace Application.DTOs.NetGsmSetting;

public record NetGsmSettingResponse(
    Guid Id,
    Guid IntegrationId,
    string UserName,
    string Password,
    string MessageHeader,
    bool IsFirst,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateNetGsmSettingRequest(
    Guid IntegrationId,
    string UserName,
    string Password,
    string MessageHeader,
    bool IsFirst);

public record UpdateNetGsmSettingRequest(
    Guid IntegrationId,
    string UserName,
    string Password,
    string MessageHeader,
    bool IsFirst,
    bool IsBlocked);
