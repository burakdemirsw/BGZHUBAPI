#nullable enable

using System;
using Application.Helpers;
using Microsoft.Extensions.Configuration;

namespace Ai.Persistance.Concretes.Services;

/// <summary>
/// Şirket anahtarlarının şifrelenmesi. Ana anahtar Token:SecurityKey'dir: o değişirse kayıtlı anahtarlar çözülemez,
/// şirketler ortak anahtara döner ve anahtarların yenilenmesi gerekir.
/// </summary>
public sealed class CompanyAiKeyCipher(IConfiguration configuration)
{
    private const string Purpose = "bgzhub:company-ai-key";

    private string MasterKey => configuration["Token:SecurityKey"] is { Length: > 0 } key
        ? key
        : throw new InvalidOperationException("Token:SecurityKey tanımlı değil.");

    public string Encrypt(Guid companyId, string apiKey) => SecretCipher.Encrypt(apiKey, MasterKey, Purpose, companyId.ToString("N"));

    public string? TryDecrypt(Guid companyId, string? encrypted) => SecretCipher.TryDecrypt(encrypted, MasterKey, Purpose, companyId.ToString("N"));
}
