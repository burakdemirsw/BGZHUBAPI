using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Application.Repositories;
using Application.Services;
using Domain.Exceptions;
using Extension.Application.DTOs.Company;
using Extension.Application.DTOs.Instagram;
using Extension.Application.Repositories;
using Extension.Application.Services.ConnectionTest;
using Extension.Application.Services.Instagram;
using Extension.Domain.Entities;
using Extension.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Extension.Persistance.Concretes.Services.Instagram;

/// <summary>
/// "Instagram ile bağlan" (Facebook Login for Business). Pencere Meta panelindeki yapılandırmayla (LoginConfigId) açılır ve
/// sistem kullanıcısı anahtarı verir; bu anahtar elle girilen erişim anahtarıyla aynı türdendir (<see cref="InstagramGraphClient"/>,
/// "EAA…"), sonrası elle girilmiş gibi çalışır. <c>state</c> sunucuda saklanır: pencereden dönen kod yalnız pencereyi açan
/// kullanıcının oturumunda ve bir kez kullanılır.
/// </summary>
public sealed class InstagramLoginService(
    IUserRepository userRepository,
    ICompanyExtensionRepository companyExtensionRepository,
    ICompanyExtensionSettingRepository settingRepository,
    IInstagramAppSettingRepository appSettingRepository,
    IExtensionConnectionTestService connectionTestService,
    IClientAppUrlResolver clientAppUrlResolver,
    IMemoryCache cache,
    IOptionsMonitor<InstagramOptions> options,
    InstagramGraphClient graphClient) : IInstagramLoginService
{
    /// <summary>Pencere bu süre içinde tamamlanmazsa yeniden açılır.</summary>
    private static readonly TimeSpan StateLifetime = TimeSpan.FromMinutes(15);

    private const string StateCacheKeyPrefix = "instagram-login-state:";

    /// <inheritdoc />
    public async Task<InstagramLoginStartResponse> StartAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var app = await GetLoginAppAsync(cancellationToken);
        var (companyId, extensionId) = await GetEnabledExtensionAsync(userId, cancellationToken);

        var redirectUri = clientAppUrlResolver.BuildUrl(InstagramCodes.LoginReturnPath);
        var state = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
        cache.Set(StateCacheKeyPrefix + state, new LoginState(userId, companyId, extensionId, redirectUri), StateLifetime);

        var query = new Dictionary<string, string>
        {
            ["client_id"] = app.AppId,
            ["redirect_uri"] = redirectUri,
            ["state"] = state,
            ["config_id"] = app.LoginConfigId,
            ["response_type"] = "code",
            ["override_default_response_type"] = "true",
            // Pencerede Facebook'un yanında "Instagram ile giriş" de çıkar: firma Facebook hesabı olmadan Instagram'la girebilir
            // (Meta, Instagram API with Unified login). Bu uygulamada yalnız Instagram'la giriş (Instagram Login) kurulumu kapalı.
            ["prompt"] = "login",
        };
        var url = $"https://www.facebook.com/{options.CurrentValue.GraphApiVersion}/dialog/oauth?"
            + string.Join('&', query.Select(pair => $"{pair.Key}={Uri.EscapeDataString(pair.Value)}"));
        return new InstagramLoginStartResponse(url);
    }

    /// <inheritdoc />
    public async Task<CompanyExtensionConnectionTestResponse> CompleteAsync(
        Guid userId, CompleteInstagramLoginRequest request, CancellationToken cancellationToken = default)
    {
        var code = request.Code?.Trim();
        var key = StateCacheKeyPrefix + request.State?.Trim();
        if (string.IsNullOrEmpty(code) || !cache.TryGetValue(key, out LoginState? state) || state is null || state.UserId != userId)
            throw InstagramErrors.LoginExpired;

        // Kod bir kez kullanılır: çevirme başarısız olsa da state silinir, pencere yeniden açılır.
        cache.Remove(key);

        var app = await GetLoginAppAsync(cancellationToken);
        var accessToken = await graphClient.ExchangeLoginCodeAsync(app.AppId, app.AppSecret, state.RedirectUri, code, cancellationToken);
        await SaveAccessTokenAsync(state.CompanyId, state.ExtensionId, accessToken, cancellationToken);

        // Test hesabı okur, kimliğini ayara yazar ve mesaj bildirimini açar; sonucu kartta görünür.
        return await connectionTestService.TestAsync(state.CompanyId, state.ExtensionId, cancellationToken);
    }

    /// <summary>Kullanıcının şirketindeki Instagram eklentisi; yoksa ya da kapalıysa hata.</summary>
    private async Task<(Guid CompanyId, Guid ExtensionId)> GetEnabledExtensionAsync(Guid userId, CancellationToken cancellationToken)
    {
        var companyId = await userRepository
            .GetWhere(user => user.Id == userId, false)
            .Select(user => user.CompanyId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw AppErrors.CompanyExtensionNotFound;

        var extension = await companyExtensionRepository
            .GetWhere(item => item.CompanyId == companyId && item.Extension.Code.ToLower() == InstagramCodes.ProviderCode, false)
            .Select(item => new { item.ExtensionId, item.IsEnabled })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw AppErrors.CompanyExtensionNotFound;

        if (!extension.IsEnabled)
            throw AppErrors.CompanyExtensionDisabled;

        return (companyId, extension.ExtensionId);
    }

    /// <summary>
    /// Anahtar doğrudan yazılır, eklenti servisinden geçmez: hemen ardından bağlantı testi çalışıp sonucu yazar, servisin test
    /// sonucunu sıfırlaması gerekmez.
    /// </summary>
    private async Task SaveAccessTokenAsync(Guid companyId, Guid extensionId, string accessToken, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var setting = await settingRepository
            .GetWhere(s => s.CompanyId == companyId && s.ExtensionId == extensionId && s.Key == InstagramCodes.SettingKeys.AccessToken)
            .FirstOrDefaultAsync(cancellationToken);

        if (setting is null)
        {
            await settingRepository.AddAsync(new CompanyExtensionSetting
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                ExtensionId = extensionId,
                Key = InstagramCodes.SettingKeys.AccessToken,
                Value = accessToken,
                CreatedDate = now,
                UpdatedDate = now,
            });
        }
        else
        {
            setting.Value = accessToken;
            setting.UpdatedDate = now;
        }

        await settingRepository.SaveChangesAsync();
    }

    /// <summary>
    /// Meta uygulamasının bilgileri: appsettings → "Instagram"; boş bırakılan değer dbo.InstagramAppSettings'ten gelir. Biri
    /// eksikse pencere açılmaz.
    /// </summary>
    private async Task<LoginApp> GetLoginAppAsync(CancellationToken cancellationToken)
    {
        var current = options.CurrentValue;
        var stored = await appSettingRepository.GetAll(false)
            .OrderByDescending(setting => setting.UpdatedDate)
            .Select(setting => new { setting.AppId, setting.AppSecret, setting.LoginConfigId })
            .FirstOrDefaultAsync(cancellationToken);

        var appId = Pick(current.AppId, stored?.AppId);
        var appSecret = Pick(current.AppSecret, stored?.AppSecret);
        var configId = Pick(current.LoginConfigId, stored?.LoginConfigId);
        if (appId is null || appSecret is null || configId is null)
            throw InstagramErrors.LoginNotConfigured;

        return new LoginApp(appId, appSecret, configId);
    }

    private static string? Pick(string? configured, string? stored)
        => !string.IsNullOrWhiteSpace(configured) ? configured.Trim()
            : !string.IsNullOrWhiteSpace(stored) ? stored.Trim()
            : null;

    private sealed record LoginApp(string AppId, string AppSecret, string LoginConfigId);

    /// <summary>Pencereyi açan kullanıcı ve şirketi; RedirectUri pencereye verilen dönüş adresidir, kod çevrilirken birebir aynısı gönderilir.</summary>
    private sealed record LoginState(Guid UserId, Guid CompanyId, Guid ExtensionId, string RedirectUri);
}
