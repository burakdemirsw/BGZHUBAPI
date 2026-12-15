using System;
using System.Buffers.Text;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.DTOs.Company;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Extension.Application.Repositories;
using Microsoft.EntityFrameworkCore;
using OrderTracking.Application.DTOs;
using OrderTracking.Application.Repositories;
using OrderTracking.Application.Services;
using OrderTracking.Domain.Entities;

namespace OrderTracking.Persistance.Concretes.Services
{
    /// <summary>
    /// Müşteriye gönderilen sipariş bağlantıları. Bağlantı siparişi tahmin edilemeyen bir anahtarla
    /// temsil eder; müşteri uçları şirket, sağlayıcı ve sipariş numarasını istekten değil kayıttan okur.
    /// Sipariş okuması ve SMS gönderimi <see cref="IOrderTrackingService"/> üzerinden yapılır.
    /// </summary>
    public class OrderTrackingLinkService : IOrderTrackingLinkService
    {
        /// <summary>Şirket ayarı tanımlı değilse bağlantının geçerlilik süresi (gün).</summary>
        private const int DefaultLifetimeDays = 30;

        private const int MaxLifetimeDays = 365;

        /// <summary>256 bit: anahtar tahmin edilerek başka bir siparişe ulaşılamasın.</summary>
        private const int TokenByteLength = 32;

        private const int DefaultPageSize = 20;
        private const int MaxPageSize = 100;

        /// <summary>İstemcideki müşteri ekranının rotası; anahtar sonuna eklenir.</summary>
        private const string ClientLinkPath = "order-tracking/link/";

        private readonly IOrderTrackingLinkRepository _linkRepository;
        private readonly ICompanyExtensionRepository _companyExtensionRepository;
        private readonly IOrderTrackingService _orderTrackingService;
        private readonly IOrderTrackingSiteSelectionService _siteSelectionService;
        private readonly ICompanySettingService _companySettingService;
        private readonly IClientAppUrlResolver _clientAppUrlResolver;

        public OrderTrackingLinkService(
            IOrderTrackingLinkRepository linkRepository,
            ICompanyExtensionRepository companyExtensionRepository,
            IOrderTrackingService orderTrackingService,
            IOrderTrackingSiteSelectionService siteSelectionService,
            ICompanySettingService companySettingService,
            IClientAppUrlResolver clientAppUrlResolver)
        {
            _linkRepository = linkRepository;
            _companyExtensionRepository = companyExtensionRepository;
            _orderTrackingService = orderTrackingService;
            _siteSelectionService = siteSelectionService;
            _companySettingService = companySettingService;
            _clientAppUrlResolver = clientAppUrlResolver;
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // Personel
        // ══════════════════════════════════════════════════════════════════════════════

        /// <summary>
        /// Siparişe bağlantı açar; sipariş numarası sağlayıcının döndüğü biçimde saklanır.
        /// </summary>
        public async Task<OrderTrackingLinkResultResponse> CreateAsync(
            CreateOrderTrackingLinkRequest request,
            Guid? createdUserId,
            string? brandName,
            string? smsProviderCode,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            await _siteSelectionService.EnsureInUseAsync(request.CompanyId, request.ExtensionId, cancellationToken);

            // Sağlayıcıda olmayan siparişe bağlantı açılmaz; extension ve şirket eşleşmesi de burada denetlenir.
            var order = await _orderTrackingService.GetOrderAsync(
                request.CompanyId, request.ExtensionId, request.OrderNo, cancellationToken);

            var settings = await _companySettingService.GetValuesAsync(request.CompanyId);
            var now = DateTime.UtcNow;

            var link = new OrderTrackingLink
            {
                Id = Guid.NewGuid(),
                CompanyId = request.CompanyId,
                ExtensionId = request.ExtensionId,
                OrderNumber = order.OrderNumber,
                Token = GenerateToken(),
                ExpireDate = now.AddDays(ResolveLifetimeDays(settings)),
                IsActive = true,
                CreatedUserId = createdUserId,
                CreatedDate = now,
                UpdatedDate = now
            };

            await _linkRepository.AddAsync(link);
            await _linkRepository.SaveChangesAsync();

            if (!request.IsSendSms)
                return new OrderTrackingLinkResultResponse(await GetResponseAsync(link.Id, cancellationToken), false, null, null);

            return await SendLinkSmsAsync(link, brandName, smsProviderCode, cancellationToken);
        }

        /// <summary>Şirketin bağlantıları; arama sipariş numarasında yapılır.</summary>
        public async Task<PagedResult<OrderTrackingLinkResponse>> GetPagedAsync(
            PaginationRequest request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            var pageNumber = Math.Max(1, request.PageNumber);
            var pageSize = request.PageSize <= 0 ? DefaultPageSize : Math.Min(request.PageSize, MaxPageSize);

            var query = _linkRepository.GetWhere(x => x.CompanyId == request.CompanyId, tracking: false);

            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var term = request.SearchTerm.Trim();
                query = query.Where(x => x.OrderNumber.Contains(term));
            }

            var totalCount = await query.CountAsync(cancellationToken);
            var links = await query
                .Include(x => x.Extension)
                .OrderByDescending(x => x.CreatedDate)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            return PagedResult<OrderTrackingLinkResponse>.Create(
                links.Select(MapToResponse).ToList(), pageNumber, pageSize, totalCount);
        }

        /// <summary>Bağlantıyı kapatır ya da yeniden açar; durum zaten istenen gibiyse kayıt değişmez.</summary>
        public async Task<OrderTrackingLinkResponse> SetActiveAsync(
            OrderTrackingLinkStatusRequest request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            var link = await GetCompanyLinkAsync(request.CompanyId, request.Id);

            if (link.IsActive != request.IsActive)
            {
                link.IsActive = request.IsActive;
                link.UpdatedDate = DateTime.UtcNow;

                _linkRepository.Update(link);
                await _linkRepository.SaveChangesAsync();
            }

            return await GetResponseAsync(link.Id, cancellationToken);
        }

        /// <summary>Bağlantıyı siparişin telefonuna gönderir; kullanılamayan bağlantı gönderilmez.</summary>
        public async Task<OrderTrackingLinkResultResponse> SendSmsAsync(
            OrderTrackingLinkSmsRequest request,
            string? brandName,
            string? smsProviderCode,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            var link = await GetCompanyLinkAsync(request.CompanyId, request.Id);
            EnsureUsable(link);

            return await SendLinkSmsAsync(link, brandName, smsProviderCode, cancellationToken);
        }

        /// <summary>
        /// Şirkette etkin, siparişi okunabilen ve uygulamada kullanılan sağlayıcılar, şirketteki önceliğe göre.
        /// </summary>
        public async Task<List<OrderTrackingLinkProviderResponse>> GetProvidersAsync(
            Guid companyId,
            CancellationToken cancellationToken = default)
        {
            var providers = await _companyExtensionRepository
                .GetWhere(x => x.CompanyId == companyId
                            && x.IsEnabled
                            && x.Extension.IsActive
                            && OrderTrackingProviderCodes.Supported.Contains(x.Extension.Code), tracking: false)
                .OrderBy(x => x.Priority)
                .Select(x => new OrderTrackingLinkProviderResponse(x.ExtensionId, x.Extension.Code, x.Extension.Name))
                .ToListAsync(cancellationToken);

            var selection = await _siteSelectionService.GetAsync(companyId, cancellationToken);
            return providers.Where(p => selection.Includes(p.Code)).ToList();
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // Müşteri
        // ══════════════════════════════════════════════════════════════════════════════

        /// <summary>Bağlantıyı siparişe çözer; kapalı veya süresi dolmuş bağlantı kabul edilmez.</summary>
        public async Task<OrderTrackingLinkContextResponse> ResolveAsync(
            string token,
            CancellationToken cancellationToken = default)
        {
            var link = await GetUsableLinkByTokenAsync(token, cancellationToken);

            return new OrderTrackingLinkContextResponse(link.CompanyId, link.ExtensionId, link.OrderNumber, link.ExpireDate);
        }

        /// <summary>
        /// Siparişin detayını döner ve açılışı kaydeder. Sayaç tek UPDATE ile artırılır; aynı anda
        /// açılan iki istek birbirinin artışını ezmez.
        /// </summary>
        public async Task<OrderTrackingLinkOrderResponse> GetOrderAsync(
            string token,
            CancellationToken cancellationToken = default)
        {
            var link = await GetUsableLinkByTokenAsync(token, cancellationToken);

            var order = await _orderTrackingService.GetOrderDetailAsync(
                link.CompanyId, link.ExtensionId, link.OrderNumber, cancellationToken);

            var now = DateTime.UtcNow;
            await _linkRepository
                .GetWhere(x => x.Id == link.Id, tracking: false)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(x => x.AccessCount, x => x.AccessCount + 1)
                    .SetProperty(x => x.LastAccessDate, now), cancellationToken);

            return new OrderTrackingLinkOrderResponse(
                link.CompanyId, link.ExtensionId, link.OrderNumber, link.ExpireDate, order);
        }

        // ══════════════════════════════════════════════════════════════════════════════
        // Yardımcılar
        // ══════════════════════════════════════════════════════════════════════════════

        private async Task<OrderTrackingLink> GetUsableLinkByTokenAsync(string token, CancellationToken cancellationToken)
        {
            var normalizedToken = token?.Trim();
            if (string.IsNullOrEmpty(normalizedToken))
                throw AppErrors.OrderTrackingLinkTokenRequired;

            var link = await _linkRepository
                .GetWhere(x => x.Token == normalizedToken, tracking: false)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw AppErrors.OrderTrackingLinkNotFound;

            EnsureUsable(link);
            return link;
        }

        /// <summary>Kapatılmış bağlantı ile hiç olmayan bağlantı müşteriye aynı hatayla döner.</summary>
        private static void EnsureUsable(OrderTrackingLink link)
        {
            if (!link.IsActive)
                throw AppErrors.OrderTrackingLinkNotFound;

            if (link.ExpireDate <= DateTime.UtcNow)
                throw AppErrors.OrderTrackingLinkExpired;
        }

        /// <summary>Personel uçları yalnızca kendi şirketinin bağlantısına erişir.</summary>
        private async Task<OrderTrackingLink> GetCompanyLinkAsync(Guid companyId, Guid id) =>
            await _linkRepository.GetSingleAsync(x => x.Id == id && x.CompanyId == companyId, tracking: true)
            ?? throw AppErrors.OrderTrackingLinkNotFound;

        /// <summary>
        /// SMS gönderimi bağlantıyı geri almaz: hata personele <c>SmsError</c> ile döner,
        /// bağlantı kopyalanıp başka kanaldan iletilebilir.
        /// </summary>
        private async Task<OrderTrackingLinkResultResponse> SendLinkSmsAsync(
            OrderTrackingLink link,
            string? brandName,
            string? smsProviderCode,
            CancellationToken cancellationToken)
        {
            string? maskedPhone = null;
            string? smsError = null;
            var isSmsSent = false;

            try
            {
                maskedPhone = await _orderTrackingService.SendOrderSmsAsync(
                    link.CompanyId, link.ExtensionId, link.OrderNumber,
                    BuildSmsMessage(link, brandName), smsProviderCode, cancellationToken);

                isSmsSent = true;

                link.SmsSentDate = DateTime.UtcNow;
                link.UpdatedDate = link.SmsSentDate.Value;
                _linkRepository.Update(link);
                await _linkRepository.SaveChangesAsync();
            }
            catch (AppException ex)
            {
                smsError = ex.Message;
            }

            return new OrderTrackingLinkResultResponse(
                await GetResponseAsync(link.Id, cancellationToken), isSmsSent, maskedPhone, smsError);
        }

        /// <summary>
        /// Doğrulama SMS'i gibi Türkçe karakter kullanılmaz: tek parça (GSM 7-bit) gönderim için.
        /// </summary>
        private string BuildSmsMessage(OrderTrackingLink link, string? brandName)
        {
            var prefix = string.IsNullOrWhiteSpace(brandName) ? string.Empty : $"{brandName.Trim()}: ";
            return $"{prefix}{link.OrderNumber} numarali siparisinizin detayina ve iade islemlerine " +
                   $"bu baglantidan ulasabilirsiniz: {BuildUrl(link.Token)}";
        }

        private async Task<OrderTrackingLinkResponse> GetResponseAsync(Guid id, CancellationToken cancellationToken)
        {
            var link = await _linkRepository
                .GetWhere(x => x.Id == id, tracking: false)
                .Include(x => x.Extension)
                .FirstAsync(cancellationToken);

            return MapToResponse(link);
        }

        private OrderTrackingLinkResponse MapToResponse(OrderTrackingLink link) =>
            new(
                link.Id,
                link.ExtensionId,
                link.Extension?.Name,
                link.OrderNumber,
                BuildUrl(link.Token),
                link.ExpireDate,
                link.IsActive,
                link.ExpireDate <= DateTime.UtcNow,
                link.AccessCount,
                link.LastAccessDate,
                link.SmsSentDate,
                link.CreatedDate);

        /// <summary>
        /// Adres kayıtta tutulmaz: personelin çalıştığı panelin adresiyle üretilir (aynı API'yi birden çok
        /// frontend kullanır), panel adresi değişirse eski bağlantılar da yeni adresle gösterilir.
        /// </summary>
        private string BuildUrl(string token) => _clientAppUrlResolver.BuildUrl(ClientLinkPath + token);

        private static string GenerateToken() =>
            Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenByteLength));

        /// <summary>Süre şirket ayarından okunur; tanım yoksa veya geçersizse 30 gün, en fazla 365 gün.</summary>
        private static int ResolveLifetimeDays(CompanySettingValues settings)
        {
            var days = settings.GetInt(CompanySettingKeys.OrderTrackingLinkLifetimeDays, DefaultLifetimeDays);
            return days <= 0 ? DefaultLifetimeDays : Math.Min(days, MaxLifetimeDays);
        }
    }
}
