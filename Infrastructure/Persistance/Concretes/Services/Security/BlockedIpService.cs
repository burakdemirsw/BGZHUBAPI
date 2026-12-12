#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Persistance.Context;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// API'ye erişimi kalıcı olarak kapatılan IP'ler (dbo.BlockedIps). Tablo script'i
    /// Migrations/2026-12-11/AddDeploySecurity.sql'dir ve projeye gömülüdür; API açılırken tablo yoksa kurulur.
    /// </summary>
    public class BlockedIpService : IBlockedIpService
    {
        private const string LogSource = "BlockedIpService";
        private const int MaxReasonLength = 500;
        private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(1);

        // Her istekte bakıldığı için liste bellekte tutulur, dakikada bir (tek istek) veritabanından yenilenir
        private static readonly SemaphoreSlim CacheLock = new(1, 1);
        private static BlockedIpCache? _cache;

        private readonly IBlockedIpRepository _blockedIpRepository;
        private readonly AIMessageDbContext _context;
        private readonly ILogService _logService;

        public BlockedIpService(
            IBlockedIpRepository blockedIpRepository,
            AIMessageDbContext context,
            ILogService logService)
        {
            _blockedIpRepository = blockedIpRepository;
            _context = context;
            _logService = logService;
        }

        /// <inheritdoc />
        public async Task<bool> IsBlockedAsync(string ipAddress)
        {
            BlockedIpCache? cache = _cache;
            if (cache is null || DateTime.UtcNow - cache.LoadedAt > CacheDuration)
                cache = await RefreshCacheAsync();

            return cache.Ips.Contains(ipAddress);
        }

        /// <inheritdoc />
        public async Task<string?> BlockAsync(string ipAddress, string reason)
        {
            string trimmedReason = reason.Length > MaxReasonLength ? reason[..MaxReasonLength] : reason;
            try
            {
                await DeploySchema.EnsureAsync(_context, _logService);

                BlockedIp? blockedIp = await _blockedIpRepository.GetSingleAsync(b => b.IpAddress == ipAddress);
                DateTime now = DateTime.Now;
                if (blockedIp is null)
                {
                    await _blockedIpRepository.AddAsync(new BlockedIp
                    {
                        Id = Guid.NewGuid(),
                        IpAddress = ipAddress,
                        Reason = trimmedReason,
                        IsActive = true,
                        CreatedDate = now,
                        UpdatedDate = now
                    });
                }
                else
                {
                    blockedIp.IsActive = true;
                    blockedIp.Reason = trimmedReason;
                    blockedIp.UpdatedDate = now;
                }

                await _blockedIpRepository.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                // Kaydedilemeyen kayıt izlemede kalırsa log yazılırken (aynı context) tekrar kaydedilmeye çalışılır
                _context.ChangeTracker.Clear();
                string message = ex.InnerException?.Message ?? ex.Message;
                await TryLogAsync($"IP engellenemedi ({ipAddress}): {message}");
                return message;
            }

            // Engel hemen geçerli olsun: önbellek sonraki yenilemeyi beklemeden güncellenir
            await CacheLock.WaitAsync();
            try
            {
                BlockedIpCache current = _cache ?? new BlockedIpCache(DateTime.MinValue, EmptyIps());
                _cache = current with { Ips = new HashSet<string>(current.Ips, StringComparer.OrdinalIgnoreCase) { ipAddress } };
            }
            finally
            {
                CacheLock.Release();
            }

            return null;
        }

        private async Task<BlockedIpCache> RefreshCacheAsync()
        {
            await CacheLock.WaitAsync();
            try
            {
                // Beklerken başka istek yenilemiş olabilir
                BlockedIpCache? cache = _cache;
                if (cache is not null && DateTime.UtcNow - cache.LoadedAt <= CacheDuration)
                    return cache;

                HashSet<string> ips;
                try
                {
                    List<string> activeIps = await _blockedIpRepository
                        .GetWhere(b => b.IsActive, tracking: false)
                        .Select(b => b.IpAddress)
                        .ToListAsync();
                    ips = new HashSet<string>(activeIps.Select(ip => ip.Trim()), StringComparer.OrdinalIgnoreCase);
                }
                catch
                {
                    // Okunamazsa (tablo henüz yok, veritabanına ulaşılamıyor) eldeki liste kullanılır, yoksa kimse
                    // engellenmez. Süre yine de yenilenir: her istek veritabanını tekrar denemesin.
                    ips = cache?.Ips ?? EmptyIps();
                }

                _cache = new BlockedIpCache(DateTime.UtcNow, ips);
                return _cache;
            }
            finally
            {
                CacheLock.Release();
            }
        }

        private static HashSet<string> EmptyIps() => new(StringComparer.OrdinalIgnoreCase);

        // Veritabanına ulaşılamıyorsa log da yazılamaz; engel kontrolü yine isteği düşürmemeli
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

        private sealed record BlockedIpCache(DateTime LoadedAt, HashSet<string> Ips);
    }
}
