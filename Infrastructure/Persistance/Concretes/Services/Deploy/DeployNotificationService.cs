#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.MailSetting;
using Application.Repositories;
using Application.Services;
using Domain.Entities;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Yayın bildirimlerini (DeployController) varsayılan mail hesabından gönderir.
    /// </summary>
    public class DeployNotificationService : IDeployNotificationService
    {
        private const string LogSource = "DeployNotification";

        private readonly IDeployAccessService _deployAccessService;
        private readonly IMailSettingRepository _mailSettingRepository;
        private readonly IMailSettingService _mailSettingService;
        private readonly ILogService _logService;

        public DeployNotificationService(
            IDeployAccessService deployAccessService,
            IMailSettingRepository mailSettingRepository,
            IMailSettingService mailSettingService,
            ILogService logService)
        {
            _deployAccessService = deployAccessService;
            _mailSettingRepository = mailSettingRepository;
            _mailSettingService = mailSettingService;
            _logService = logService;
        }

        /// <inheritdoc />
        public async Task SendAsync(string subject, string body)
        {
            try
            {
                MailSetting? mailSetting = await _mailSettingRepository
                    .GetSingleAsync(ms => ms.IsFirst && !ms.IsBlocked, tracking: false);
                if (mailSetting is null)
                {
                    await TryLogAsync($"Yayın bildirimi gönderilmedi: varsayılan mail hesabı (MailSettings, IsFirst) yok. Konu: {subject}");
                    return;
                }

                List<string> recipients = (await _deployAccessService.GetNotifyEmailsAsync()).ToList();
                if (recipients.Count == 0)
                    recipients.Add(mailSetting.UserName);

                // MailMessage.To virgülle ayrılmış birden çok adresi kabul eder
                SendMailResponse result = await _mailSettingService.SendMailAsync(
                    new SendMailRequest(mailSetting.Id, string.Join(",", recipients), subject, body, IsHtml: false));
                if (!result.IsSent)
                    await TryLogAsync($"Yayın bildirimi gönderilemedi: {result.Message} Konu: {subject}");
            }
            catch (Exception ex)
            {
                // Bildirim gönderilemedi diye yayının / reddin sonucu değişmez
                await TryLogAsync($"Yayın bildirimi gönderilemedi: {ex.GetType().Name}: {ex.Message} Konu: {subject}");
            }
        }

        private async Task TryLogAsync(string message)
        {
            try
            {
                await _logService.LogWarningAsync(message, LogSource, "-", "-", "-", "-");
            }
            catch
            {
                // log da yazılamadı
            }
        }
    }
}
