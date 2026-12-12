#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.Repositories;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Persistance.Context;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Terminalden yayının veritabanındaki ayarları: izinli IP'ler (dbo.DeployAllowedIps) ve bildirim alıcıları
    /// (dbo.DeployNotifyEmails).
    /// </summary>
    // Yalnız yayın uçlarına gelen isteklerde okunur (seyrek); önbellek tutulmaz, değişiklik hemen geçerli olur
    public class DeployAccessService : IDeployAccessService
    {
        private const string LogSource = "DeployAccessService";

        private readonly IDeployAllowedIpRepository _deployAllowedIpRepository;
        private readonly IDeployNotifyEmailRepository _deployNotifyEmailRepository;
        private readonly AIMessageDbContext _context;
        private readonly ILogService _logService;

        public DeployAccessService(
            IDeployAllowedIpRepository deployAllowedIpRepository,
            IDeployNotifyEmailRepository deployNotifyEmailRepository,
            AIMessageDbContext context,
            ILogService logService)
        {
            _deployAllowedIpRepository = deployAllowedIpRepository;
            _deployNotifyEmailRepository = deployNotifyEmailRepository;
            _context = context;
            _logService = logService;
        }

        /// <inheritdoc />
        public Task EnsureTablesAsync() => DeploySchema.EnsureAsync(_context, _logService);

        /// <inheritdoc />
        public async Task<IReadOnlyList<string>> GetAllowedIpsAsync()
        {
            try
            {
                await EnsureTablesAsync();
                List<string> ips = await _deployAllowedIpRepository
                    .GetWhere(ip => ip.IsActive, tracking: false)
                    .Select(ip => ip.IpAddress)
                    .ToListAsync();
                List<string> trimmed = ips.Select(ip => ip.Trim()).Where(ip => ip.Length > 0).ToList();
                if (trimmed.Count > 0)
                    return trimmed;
            }
            catch (Exception ex)
            {
                await TryLogAsync($"İzinli IP'ler (dbo.DeployAllowedIps) okunamadı, varsayılan IP kullanıldı: {ex.Message}");
            }

            return new[] { DeploySettings.DefaultAllowedIps };
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<string>> GetNotifyEmailsAsync()
        {
            try
            {
                await EnsureTablesAsync();
                List<string> emails = await _deployNotifyEmailRepository
                    .GetWhere(email => email.IsActive, tracking: false)
                    .Select(email => email.Email)
                    .ToListAsync();
                return emails.Select(email => email.Trim()).Where(email => email.Length > 0).ToList();
            }
            catch (Exception ex)
            {
                await TryLogAsync($"Bildirim alıcıları (dbo.DeployNotifyEmails) okunamadı: {ex.Message}");
                return Array.Empty<string>();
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
                // log yazılamadı
            }
        }
    }
}
