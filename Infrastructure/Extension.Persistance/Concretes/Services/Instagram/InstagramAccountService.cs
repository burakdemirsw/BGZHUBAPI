using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.Repositories;
using Extension.Application.Services.ConnectionTest;
using Extension.Application.Services.Instagram;
using Extension.Application.Services.Marketplace;
using Extension.Domain.Entities;
using Extension.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Extension.Persistance.Concretes.Services.Instagram;

/// <summary>
/// Firmanın Instagram hesabını bağlar: erişim anahtarıyla hesabı okur, kimliğini ve kullanıcı adını eklenti ayarına yazar
/// (gelen mesajın firması bu kimlikle bulunur) ve hesabın mesaj bildirimlerini açar.
/// </summary>
public sealed class InstagramAccountService(
    IMarketplaceCredentialProvider credentialProvider,
    IExtensionDefinitionRepository definitionRepository,
    ICompanyExtensionSettingRepository settingRepository,
    InstagramGraphClient graphClient) : IInstagramAccountService
{
    /// <inheritdoc />
    public async Task<string> LinkAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var credentials = await credentialProvider.GetCredentialsAsync(companyId, InstagramCodes.ProviderCode, cancellationToken);
        var accessToken = credentials.Get(InstagramCodes.SettingKeys.AccessToken) ?? throw InstagramErrors.AccessTokenMissing;

        var account = await graphClient.GetAccountAsync(accessToken, cancellationToken);
        await graphClient.SubscribeToMessagesAsync(accessToken, account.UserId, cancellationToken);

        var extensionId = await definitionRepository
            .GetWhere(d => d.Code.ToLower() == InstagramCodes.ProviderCode, tracking: false)
            .Select(d => d.Id)
            .FirstAsync(cancellationToken);
        var now = DateTime.UtcNow;
        await SaveSettingAsync(companyId, extensionId, InstagramCodes.SettingKeys.AccountId, account.UserId, now, cancellationToken);
        await SaveSettingAsync(companyId, extensionId, InstagramCodes.SettingKeys.Username, account.Username ?? string.Empty, now, cancellationToken);
        await settingRepository.SaveChangesAsync();

        return string.IsNullOrEmpty(account.Username)
            ? "Instagram'a bağlanıldı. Hesaba gelen mesajlar Sohbetler'de görünecek."
            : $"Instagram'a bağlanıldı: @{account.Username}. Hesaba gelen mesajlar Sohbetler'de görünecek.";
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

/// <summary>Instagram'da bağlantı testi hesabı bağlamaktır: anahtar geçersizse ya da bildirim açılamazsa test başarısız olur.</summary>
public sealed class InstagramConnectionTester(IInstagramAccountService accountService) : IExtensionConnectionTester
{
    public string ProviderCode => ExtensionConnectionTestCodes.Instagram;

    public Task<string> TestAsync(Guid companyId, CancellationToken cancellationToken)
        => accountService.LinkAsync(companyId, cancellationToken);
}
