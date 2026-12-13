using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Extension.Application.DTOs.Sms;
using Extension.Application.Services.Sms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Storefront.Application.Repositories;
using Storefront.Domain.Entities;
using Storefront.Persistance.Context.Configurations;

namespace Storefront.Persistance.Concretes.Services.Sms;

/// <summary>Asistanın göndereceği SMS.</summary>
/// <param name="Type">StorefrontCodes.SmsTypes</param>
/// <param name="Phone">5XXXXXXXXX</param>
/// <param name="ProviderCode">Mağazanın seçtiği terminalin sağlayıcı kodu; boşsa şirketin açık SMS sağlayıcısı kullanılır.</param>
/// <param name="Secret">Metinde geçen gizli değer (doğrulama kodu); kayda yazılırken kapatılır.</param>
public sealed record StorefrontSms(
    Guid CompanyId,
    Guid SessionId,
    string Type,
    string Phone,
    string Message,
    string? ProviderCode = null,
    string? Secret = null);

/// <summary>
/// Asistanın bütün SMS'leri buradan gider: SMS gönderilir ve sonucu SMS Raporu için kaydedilir. Yeni bir SMS türü
/// <see cref="ISmsSenderService"/>'i doğrudan çağırmaz, yoksa raporda görünmez.
/// </summary>
public class StorefrontSmsSender(
    ISmsSenderService smsSender,
    IServiceScopeFactory scopeFactory,
    ILogger<StorefrontSmsSender> logger)
{
    /// <summary>Gönderilemeyen SMS hata atmaz, başarısız sonuç döner. Kaydın yazılamaması gönderimi etkilemez.</summary>
    public async Task<SmsSendResult> SendAsync(StorefrontSms sms, CancellationToken cancellationToken = default)
    {
        SmsSendResult result;
        try
        {
            result = await smsSender.SendSmsAsync(
                sms.CompanyId, AppCodes.StorefrontAssistant, "0" + sms.Phone, sms.Message, sms.ProviderCode, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Asistan SMS'i gönderilemedi. Type={SmsType}, Session={SessionId}", sms.Type, sms.SessionId);
            result = new SmsSendResult(false, null, null, "SMS terminaline ulaşılamadı.");
        }

        await RecordAsync(sms, result);
        return result;
    }

    /// <summary>
    /// Ayrı bağlamda yazılır: çağıranın henüz kaydetmediği değişiklikler bu kayıtla birlikte veritabanına gitmez. SMS gittiği için
    /// ziyaretçi sayfayı kapatsa da kayıt yazılır (iptal bilgisi kullanılmaz).
    /// </summary>
    private async Task RecordAsync(StorefrontSms sms, SmsSendResult result)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<IStorefrontRepository<StorefrontSmsMessage>>();
            var now = DateTime.UtcNow;
            await repository.AddAsync(new StorefrontSmsMessage
            {
                Id = Guid.NewGuid(),
                CompanyId = sms.CompanyId,
                SessionId = sms.SessionId,
                SmsType = sms.Type,
                Phone = sms.Phone,
                Message = Truncate(MaskSecret(sms), StorefrontSmsMessageConfiguration.MaxMessageLength),
                ProviderCode = result.ProviderCode ?? sms.ProviderCode,
                IsSent = result.IsSuccess,
                ProviderMessageId = Truncate(result.ProviderMessageId, StorefrontSmsMessageConfiguration.MaxProviderMessageIdLength),
                ErrorMessage = result.IsSuccess
                    ? null
                    : Truncate(result.ErrorMessage ?? result.ErrorCode, StorefrontSmsMessageConfiguration.MaxErrorMessageLength),
                CreatedDate = now,
                UpdatedDate = now,
            });
            await repository.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Asistan SMS'i rapora yazılamadı. Type={SmsType}, Session={SessionId}, IsSent={IsSent}", sms.Type, sms.SessionId, result.IsSuccess);
        }
    }

    private static string MaskSecret(StorefrontSms sms)
        => string.IsNullOrEmpty(sms.Secret) ? sms.Message : sms.Message.Replace(sms.Secret, new string('*', sms.Secret.Length), StringComparison.Ordinal);

    private static string? Truncate(string? value, int maxLength) => value is { } text && text.Length > maxLength ? text[..maxLength] : value;
}
