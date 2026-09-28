using System;

namespace Extension.Application.DTOs.Verification;

/// <summary>
/// Müşterinin girdiği kodun doğrulanması isteği.
/// </summary>
public sealed record VerifyVerificationCodeRequest(
    Guid CompanyId,
    Guid ExtensionId,
    string ReferenceNumber,
    string Key);
