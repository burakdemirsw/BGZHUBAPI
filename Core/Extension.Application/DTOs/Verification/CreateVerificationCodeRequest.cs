using System;

namespace Extension.Application.DTOs.Verification;

/// <summary>
/// Belge için yeni doğrulama kodu üretme isteği. Kod servis tarafından üretilir, istekte gönderilmez.
/// </summary>
public sealed record CreateVerificationCodeRequest(
    Guid CompanyId,
    Guid ExtensionId,
    string ReferenceNumber);
