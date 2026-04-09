using System;

namespace Application.DTOs.AwsS3Setting;

public record AwsS3SettingResponse(
    Guid Id,
    string Region,
    string BucketName,
    string AccessKey,
    string SecretKey,
    bool IsActive,
    bool IsBlocked,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateAwsS3SettingRequest(
    string Region,
    string BucketName,
    string AccessKey,
    string SecretKey,
    bool IsActive);

public record UpdateAwsS3SettingRequest(
    string Region,
    string BucketName,
    string AccessKey,
    string SecretKey,
    bool IsActive,
    bool IsBlocked);
