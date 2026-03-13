using System;

namespace Application.DTOs.NetGsmSetting;

public record NetGsmSettingResponse(
    Guid Id,
    string UserName,
    string Password,
    string MessageHeader,
    bool IsFirst,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateNetGsmSettingRequest(
    string UserName,
    string Password,
    string MessageHeader,
    bool IsFirst);

public record UpdateNetGsmSettingRequest(
    string UserName,
    string Password,
    string MessageHeader,
    bool IsFirst,
    bool IsBlocked);
