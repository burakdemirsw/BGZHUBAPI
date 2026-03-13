using System;

namespace Application.DTOs.NetGsmSetting;

public record NetGsmSettingResponse(
    Guid Id,
    Guid ApplicationId,
    string UserName,
    string Password,
    string MessageHeader,
    bool IsFirst,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateNetGsmSettingRequest(
    Guid ApplicationId,
    string UserName,
    string Password,
    string MessageHeader,
    bool IsFirst);

public record UpdateNetGsmSettingRequest(
    Guid ApplicationId,
    string UserName,
    string Password,
    string MessageHeader,
    bool IsFirst,
    bool IsBlocked);
