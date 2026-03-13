using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;
using Application.DTOs.MailSetting;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services
{
    public class MailSettingService : IMailSettingService
    {
        private readonly IMailSettingRepository _mailSettingRepository;

        public MailSettingService(IMailSettingRepository mailSettingRepository)
        {
            _mailSettingRepository = mailSettingRepository;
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

        public async Task<List<MailSettingResponse>> GetByApplicationIdAsync(Guid applicationId)
        {
            var items = await _mailSettingRepository
                .GetWhere(ms => ms.ApplicationId == applicationId, tracking: false)
                .ToListAsync();
            return items.Select(ms => MapToResponse(ms)).ToList();
        }

        public async Task<MailSettingResponse> CreateAsync(CreateMailSettingRequest request)
        {
            var ms = new MailSetting
            {
                Id = Guid.NewGuid(),
                ApplicationId = request.ApplicationId,
                UserName = request.UserName,
                Password = request.Password,
                ApplicationPassword = request.ApplicationPassword,
                SmtpAddress = request.SmtpAddress,
                SmtpPort = request.SmtpPort,
                IsFirst = request.IsFirst,
                IsBlocked = false,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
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

            ms.ApplicationId = request.ApplicationId;
            ms.UserName = request.UserName;
            ms.Password = request.Password;
            ms.ApplicationPassword = request.ApplicationPassword;
            ms.SmtpAddress = request.SmtpAddress;
            ms.SmtpPort = request.SmtpPort;
            ms.IsFirst = request.IsFirst;
            ms.IsBlocked = request.IsBlocked;
            ms.UpdatedDate = DateTime.UtcNow;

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
                ms.Id, ms.ApplicationId, ms.UserName, ms.Password,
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

            var password = !string.IsNullOrWhiteSpace(setting.ApplicationPassword)
                ? setting.ApplicationPassword
                : setting.Password;

            using var message = new MailMessage
            {
                From = new MailAddress(setting.UserName),
                Subject = request.Subject,
                Body = request.Body,
                IsBodyHtml = request.IsHtml
            };
            message.To.Add(request.To);

            using var client = new SmtpClient(setting.SmtpAddress, setting.SmtpPort)
            {
                Credentials = new NetworkCredential(setting.UserName, password),
                EnableSsl = true
            };

            try
            {
                await client.SendMailAsync(message);
                return new SendMailResponse(true, "Mail başarıyla gönderildi.");
            }
            catch (SmtpException ex)
            {
                return new SendMailResponse(false, $"Mail gönderilemedi: {ex.Message}");
            }
        }
    }
}
