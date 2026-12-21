using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Instagram;
using Extension.Application.Repositories;
using Extension.Application.Services.ConnectionTest;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.WhatsApp;
using Extension.Domain.Entities;
using Extension.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Extension.Persistance.Concretes.Services.WhatsApp;

/// <summary>
/// Firmanın WhatsApp numarasını bağlar: erişim anahtarının BGZHUB'ın Meta uygulamasına ait olduğunu (bildirimler o uygulamanın
/// adresine gelir) ve numaranın WhatsApp Business hesabında olduğunu doğrular, hesabın mesaj bildirimlerini uygulamaya açar ve
/// numarayı eklenti ayarına yazar (gelen mesajın firması bu kimlikle bulunur). Uygulamanın kimliği Instagram'ınkiyle aynıdır
/// (appsettings → Instagram:AppId, boşsa dbo.InstagramAppSettings.AppId); ayarlanmamışsa bu denetim atlanır.
/// </summary>
public sealed class WhatsAppAccountService(
    IMarketplaceCredentialProvider credentialProvider,
    IExtensionDefinitionRepository definitionRepository,
    ICompanyExtensionSettingRepository settingRepository,
    IInstagramAppSettingRepository appSettingRepository,
    IOptionsMonitor<InstagramOptions> options,
    WhatsAppGraphClient graphClient) : IWhatsAppAccountService
{
    /// <inheritdoc />
    public async Task<string> LinkAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var credentials = await credentialProvider.GetCredentialsAsync(companyId, WhatsAppCodes.ProviderCode, cancellationToken);
        var accessToken = credentials.Get(WhatsAppCodes.SettingKeys.AccessToken) ?? throw WhatsAppErrors.AccessTokenMissing;
        var phoneNumberId = Digits(credentials.Get(WhatsAppCodes.SettingKeys.PhoneNumberId)) ?? throw WhatsAppErrors.PhoneNumberIdMissing;
        var businessAccountId = Digits(credentials.Get(WhatsAppCodes.SettingKeys.BusinessAccountId)) ?? throw WhatsAppErrors.BusinessAccountIdMissing;

        var expectedAppId = await GetAppIdAsync(cancellationToken);
        if (expectedAppId is not null && await graphClient.GetAppIdAsync(accessToken, cancellationToken) is { } tokenAppId && tokenAppId != expectedAppId)
            throw WhatsAppErrors.ForeignApp;

        var profile = await graphClient.GetPhoneNumberAsync(accessToken, phoneNumberId, cancellationToken);
        if (!await graphClient.HasPhoneNumberAsync(accessToken, businessAccountId, phoneNumberId, cancellationToken))
            throw WhatsAppErrors.PhoneNumberNotInAccount;
        await graphClient.SubscribeAppAsync(accessToken, businessAccountId, cancellationToken);

        var extensionId = await definitionRepository
            .GetWhere(d => d.Code.ToLower() == WhatsAppCodes.ProviderCode, tracking: false)
            .Select(d => d.Id)
            .FirstAsync(cancellationToken);
        var now = DateTime.UtcNow;
        await SaveSettingAsync(companyId, extensionId, WhatsAppCodes.SettingKeys.LinkedPhoneNumberId, phoneNumberId, now, cancellationToken);
        await SaveSettingAsync(companyId, extensionId, WhatsAppCodes.SettingKeys.DisplayPhoneNumber, profile.DisplayPhoneNumber ?? string.Empty, now, cancellationToken);
        await SaveSettingAsync(companyId, extensionId, WhatsAppCodes.SettingKeys.VerifiedName, profile.VerifiedName ?? string.Empty, now, cancellationToken);
        await settingRepository.SaveChangesAsync();

        var name = string.Join(" · ", new[] { profile.DisplayPhoneNumber, profile.VerifiedName }.Where(v => !string.IsNullOrWhiteSpace(v)));
        return name.Length == 0
            ? "WhatsApp'a bağlanıldı. Numaraya gelen mesajlar Sohbetler'de görünecek."
            : $"WhatsApp'a bağlanıldı: {name}. Numaraya gelen mesajlar Sohbetler'de görünecek.";
    }

    /// <summary>BGZHUB'ın Meta uygulamasının kimliği; ayarlanmamışsa null.</summary>
    private async Task<string?> GetAppIdAsync(CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(options.CurrentValue.AppId))
            return options.CurrentValue.AppId.Trim();

        var stored = await appSettingRepository.GetAll(false)
            .OrderByDescending(setting => setting.UpdatedDate)
            .Select(setting => setting.AppId)
            .FirstOrDefaultAsync(cancellationToken);
        return string.IsNullOrWhiteSpace(stored) ? null : stored.Trim();
    }

    /// <summary>Kimlikler yalnız rakamdır; kopyalarken gelen boşluk ve işaretler atılır. Boşsa null.</summary>
    private static string? Digits(string? value)
    {
        var digits = new string((value ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
        return digits.Length == 0 ? null : digits;
    }

    /// <summary>
    /// Ayar doğrudan yazılır, eklenti servisinden geçmez: oradan geçen bağlantı bilgisi değişikliği testi sıfırlar, bu değer
    /// ise testin kendi sonucudur.
    /// </summary>
    private async Task SaveSettingAsync(Guid companyId, Guid extensionId, string key, string value, DateTime now, CancellationToken cancellationToken)
    {
        var setting = await settingRepository
            .GetWhere(s => s.CompanyId == companyId && s.ExtensionId == extensionId && s.Key == key)
            .FirstOrDefaultAsync(cancellationToken);

        if (setting is null)
        {
            await settingRepository.AddAsync(new CompanyExtensionSetting
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                ExtensionId = extensionId,
                Key = key,
                Value = value,
                CreatedDate = now,
                UpdatedDate = now,
            });
        }
        else if (setting.Value != value)
        {
            setting.Value = value;
            setting.UpdatedDate = now;
        }
    }
}

/// <summary>WhatsApp'ta bağlantı testi numarayı bağlamaktır: bilgiler geçersizse ya da bildirim açılamazsa test başarısız olur.</summary>
public sealed class WhatsAppConnectionTester(IWhatsAppAccountService accountService) : IExtensionConnectionTester
{
    public string ProviderCode => ExtensionConnectionTestCodes.WhatsApp;

    public Task<string> TestAsync(Guid companyId, CancellationToken cancellationToken)
        => accountService.LinkAsync(companyId, cancellationToken);
}
