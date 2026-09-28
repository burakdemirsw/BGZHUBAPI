using System;

namespace Extension.Application.DTOs.Verification;

/// <summary>
/// Doğrulama kodu kaydının dışarı dönen hali.
/// </summary>
public sealed record VerificationCodeResponse(
    Guid Id,
    string ReferenceNumber,
    Guid CompanyId,
    Guid ExtensionId,
    string ExtensionCode,
    string Key,
    bool IsActive,
    DateTime ExpireDate,
    DateTime CreatedDate,
    DateTime UpdatedDate)
{
    /// <summary>Kodun kalan geçerlilik süresi (saniye); süresi dolmuşsa 0.</summary>
    public int RemainingSeconds
    {
        get
        {
            var remaining = (ExpireDate - DateTime.UtcNow).TotalSeconds;
            return remaining <= 0 ? 0 : (int)Math.Ceiling(remaining);
        }
    }
}
