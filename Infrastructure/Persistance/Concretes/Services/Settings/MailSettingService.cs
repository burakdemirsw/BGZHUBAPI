using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Threading;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.MailSetting;
using Application.Repositories;
using Application.Services;
using Application.Services.Settings;
using Domain.Entities;
using Ai.Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class MailSettingService : IMailSettingService
    {
        private readonly IMailSettingRepository _mailSettingRepository;
        private readonly IEmailTemplateService _emailTemplateService;

        public MailSettingService(
            IMailSettingRepository mailSettingRepository,
            IEmailTemplateService emailTemplateService)
        {
            _mailSettingRepository = mailSettingRepository;
            _emailTemplateService = emailTemplateService;
        }

        public async Task<List<MailSettingResponse>> GetAllAsync()
        {
            var items = await _mailSettingRepository.GetAll(tracking: false).ToListAsync();
            return items.Select(ms => MapToResponse(ms)).ToList();
        }

        public async Task<MailSettingResponse> GetByIdAsync(Guid id)
        {
            var ms = await _mailSettingRepository.GetByIdAsync(id);
            if (ms is null)
                throw AppErrors.MailSettingNotFound;

            return MapToResponse(ms);
        }

        public async Task<MailSettingResponse> CreateAsync(CreateMailSettingRequest request)
        {
            var ms = new MailSetting
            {
                Id = Guid.NewGuid(),
                UserName = request.UserName,
                Password = request.Password,
                ApplicationPassword = request.ApplicationPassword,
                SmtpAddress = request.SmtpAddress,
                SmtpPort = request.SmtpPort,
                IsFirst = request.IsFirst,
                IsBlocked = false,
                CreatedDate = DateTime.Now,
                UpdatedDate = DateTime.Now
            };

            await _mailSettingRepository.AddAsync(ms);
            await _mailSettingRepository.SaveChangesAsync();

            return MapToResponse(ms);
        }

        public async Task UpdateAsync(Guid id, UpdateMailSettingRequest request)
        {
            var ms = await _mailSettingRepository.GetByIdAsync(id);
            if (ms is null)
                throw AppErrors.MailSettingNotFound;

            ms.UserName = request.UserName;
            ms.Password = request.Password;
            ms.ApplicationPassword = request.ApplicationPassword;
            ms.SmtpAddress = request.SmtpAddress;
            ms.SmtpPort = request.SmtpPort;
            ms.IsFirst = request.IsFirst;
            ms.IsBlocked = request.IsBlocked;
            ms.UpdatedDate = DateTime.Now;

            _mailSettingRepository.Update(ms);
            await _mailSettingRepository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var ms = await _mailSettingRepository.GetByIdAsync(id);
            if (ms is null)
                throw AppErrors.MailSettingNotFound;

            _mailSettingRepository.Remove(ms);
            await _mailSettingRepository.SaveChangesAsync();
        }

        private static MailSettingResponse MapToResponse(MailSetting ms)
        {
            return new MailSettingResponse(
                ms.Id, ms.UserName, ms.Password,
                ms.ApplicationPassword, ms.SmtpAddress, ms.SmtpPort,
                ms.IsFirst, ms.IsBlocked, ms.CreatedDate, ms.UpdatedDate);
        }

        public async Task<SendMailResponse> SendMailAsync(SendMailRequest request)
        {
            var setting = await _mailSettingRepository.GetByIdAsync(request.MailSettingId);
            if (setting is null)
                throw AppErrors.MailSettingNotFound;

            if (setting.IsBlocked)
                throw AppErrors.MailSettingBlocked;

            using var message = new MailMessage
            {
                From = new MailAddress(setting.UserName),
                Subject = request.Subject,
                Body = request.Body,
                IsBodyHtml = request.IsHtml
            };
            message.To.Add(request.To);

            return await DeliverAsync(setting, message, CancellationToken.None);
        }

        /// <inheritdoc />
        public async Task<SendMailResponse> SendFromDefaultAsync(OutgoingMail mail, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(mail);

            var setting = await _mailSettingRepository
                .GetWhere(ms => ms.IsFirst && !ms.IsBlocked, tracking: false)
                .FirstOrDefaultAsync(cancellationToken) ?? throw AppErrors.MailDefaultAccountMissing;

            using var message = new MailMessage
            {
                From = new MailAddress(setting.UserName, mail.SenderName),
                Subject = mail.Subject,
                Body = mail.HtmlBody,
                IsBodyHtml = true
            };
            message.To.Add(new MailAddress(mail.To));
            if (!string.IsNullOrWhiteSpace(mail.ReplyTo))
                message.ReplyToList.Add(new MailAddress(mail.ReplyTo));
            // Ek, MailMessage ile birlikte kapatılır.
            if (mail.Attachment is { } attachment)
                message.Attachments.Add(new Attachment(new MemoryStream(attachment.Content), attachment.FileName, attachment.ContentType));

            return await DeliverAsync(setting, message, cancellationToken);
        }

        private static async Task<SendMailResponse> DeliverAsync(MailSetting setting, MailMessage message, CancellationToken cancellationToken)
        {
            var password = !string.IsNullOrWhiteSpace(setting.ApplicationPassword)
                ? setting.ApplicationPassword
                : setting.Password;

            using var client = new SmtpClient(setting.SmtpAddress, setting.SmtpPort)
            {
                Credentials = new NetworkCredential(setting.UserName, password),
                EnableSsl = true
            };

            try
            {
                await client.SendMailAsync(message, cancellationToken);
                return new SendMailResponse(true, "Mail başarıyla gönderildi.");
            }
            catch (SmtpException ex)
            {
                return new SendMailResponse(false, $"Mail gönderilemedi: {ex.Message}");
            }
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // TEMPLATE MAIL METOTLARI
        // ══════════════════════════════════════════════════════════════════════════════

        /// <inheritdoc />
        public async Task<SendMailResponse> SendRegisterMailAsync(SendRegisterMailRequest request)
        {
            var placeholders = new Dictionary<string, string>
            {
                ["UserName"] = request.UserName,
                ["Email"] = request.Email,
                ["RegisterDate"] = request.RegisterDate,
                ["LoginUrl"] = request.LoginUrl
            };

            return await SendWithTemplateAsync(
                request.MailSettingId, request.To,
                "SellenticAI - Hoş Geldiniz",
                EmailTemplateType.Register, placeholders);
        }

        /// <inheritdoc />
        public async Task<SendMailResponse> SendOrderReceivedMailAsync(SendOrderReceivedMailRequest request)
        {
            var placeholders = new Dictionary<string, string>
            {
                ["UserName"] = request.UserName,
                ["OrderNumber"] = request.OrderNumber,
                ["CustomerName"] = request.CustomerName,
                ["OrderTotal"] = request.OrderTotal,
                ["OrderDate"] = request.OrderDate,
                ["DetailUrl"] = request.DetailUrl
            };

            return await SendWithTemplateAsync(
                request.MailSettingId, request.To,
                "Yeni Sipariş Alındı",
                EmailTemplateType.OrderReceived, placeholders);
        }

        /// <inheritdoc />
        public async Task<SendMailResponse> SendRequestReceivedMailAsync(SendRequestReceivedMailRequest request)
        {
            var placeholders = new Dictionary<string, string>
            {
                ["UserName"] = request.UserName,
                ["RequestNumber"] = request.RequestNumber,
                ["RequestCategory"] = request.RequestCategory,
                ["RequestPriority"] = request.RequestPriority,
                ["RequestDate"] = request.RequestDate,
                ["DetailUrl"] = request.DetailUrl
            };

            return await SendWithTemplateAsync(
                request.MailSettingId, request.To,
                "Talebiniz Alındı",
                EmailTemplateType.RequestReceived, placeholders);
        }

        /// <inheritdoc />
        public async Task<SendMailResponse> SendSocialMediaConnectedMailAsync(SendSocialMediaConnectedMailRequest request)
        {
            var placeholders = new Dictionary<string, string>
            {
                ["UserName"] = request.UserName,
                ["Platform"] = request.Platform,
                ["AccountName"] = request.AccountName,
                ["ConnectedDate"] = request.ConnectedDate,
                ["DetailUrl"] = request.DetailUrl
            };

            return await SendWithTemplateAsync(
                request.MailSettingId, request.To,
                "Yeni Sosyal Medya Hesabı Bağlandı",
                EmailTemplateType.SocialMediaConnected, placeholders);
        }

        /// <inheritdoc />
        public async Task<SendMailResponse> SendIntegrationConnectedMailAsync(SendIntegrationConnectedMailRequest request)
        {
            var placeholders = new Dictionary<string, string>
            {
                ["UserName"] = request.UserName,
                ["IntegrationName"] = request.IntegrationName,
                ["AccountName"] = request.AccountName,
                ["ConnectedDate"] = request.ConnectedDate,
                ["DetailUrl"] = request.DetailUrl
            };

            return await SendWithTemplateAsync(
                request.MailSettingId, request.To,
                "Yeni Entegrasyon Hesabı Bağlandı",
                EmailTemplateType.IntegrationConnected, placeholders);
        }

        /// <inheritdoc />
        public async Task<SendMailResponse> SendSubsChangedMailAsync(SendSubsChangedMailRequest request)
        {
            var placeholders = new Dictionary<string, string>
            {
                ["UserName"] = request.UserName,
                ["PreviousPlan"] = request.PreviousPlan,
                ["NewPlan"] = request.NewPlan,
                ["EffectiveDate"] = request.EffectiveDate,
                ["DetailUrl"] = request.DetailUrl
            };

            return await SendWithTemplateAsync(
                request.MailSettingId, request.To,
                "Aboneliğiniz Değiştirildi",
                EmailTemplateType.SubsChanged, placeholders);
        }

        /// <inheritdoc />
        public async Task<SendMailResponse> SendSubsCancelledMailAsync(SendSubsCancelledMailRequest request)
        {
            var placeholders = new Dictionary<string, string>
            {
                ["UserName"] = request.UserName,
                ["PlanName"] = request.PlanName,
                ["CancellationDate"] = request.CancellationDate,
                ["EndDate"] = request.EndDate,
                ["DetailUrl"] = request.DetailUrl
            };

            return await SendWithTemplateAsync(
                request.MailSettingId, request.To,
                "Aboneliğiniz İptal Edildi",
                EmailTemplateType.SubsCancelled, placeholders);
        }

        /// <inheritdoc />
        public async Task<SendMailResponse> SendPaymentReceivedMailAsync(SendPaymentReceivedMailRequest request)
        {
            var placeholders = new Dictionary<string, string>
            {
                ["UserName"] = request.UserName,
                ["TransactionId"] = request.TransactionId,
                ["PlanName"] = request.PlanName,
                ["Amount"] = request.Amount,
                ["PaymentDate"] = request.PaymentDate,
                ["DetailUrl"] = request.DetailUrl
            };

            return await SendWithTemplateAsync(
                request.MailSettingId, request.To,
                "Ödemeniz Başarıyla Alındı",
                EmailTemplateType.PaymentReceived, placeholders);
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // PRIVATE HELPER
        // ══════════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Şablon türünü render edip SMTP üzerinden gönderir.
        /// Tüm template mail metodları bu ortak metodu kullanır.
        /// </summary>
        private async Task<SendMailResponse> SendWithTemplateAsync(
            Guid mailSettingId,
            string to,
            string subject,
            EmailTemplateType templateType,
            Dictionary<string, string> placeholders)
        {
            var body = await _emailTemplateService.GetRenderedTemplateAsync(templateType, placeholders);

            return await SendMailAsync(new SendMailRequest(
                mailSettingId, to, subject, body, IsHtml: true));
        }
    }
}
