using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.OrderTracking;
using Extension.Application.Services;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Return;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Exceptions;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Return
{
    /// <inheritdoc />
    public sealed class WmsReturnClaimOrderStatusSettingService : IWmsReturnClaimOrderStatusSettingService
    {
        private readonly WmsDbContext _context;
        private readonly IOrderTrackingLinkService _orderTrackingLinkService;
        private readonly IOrderReturnStatusService _orderReturnStatusService;

        public WmsReturnClaimOrderStatusSettingService(
            WmsDbContext context,
            IOrderTrackingLinkService orderTrackingLinkService,
            IOrderReturnStatusService orderReturnStatusService)
        {
            _context = context;
            _orderTrackingLinkService = orderTrackingLinkService;
            _orderReturnStatusService = orderReturnStatusService;
        }

        /// <inheritdoc />
        public async Task<List<WmsReturnClaimOrderStatusSettingResponse>> GetAsync(
            Guid companyId,
            CancellationToken cancellationToken = default)
        {
            var sites = await _orderTrackingLinkService.GetProvidersAsync(companyId, cancellationToken);
            var rows = await _context.Set<WmsReturnClaimOrderStatusSetting>().AsNoTracking()
                .Where(s => s.CompanyId == companyId)
                .ToDictionaryAsync(s => s.ExtensionId, cancellationToken);

            return sites.Select(site =>
            {
                var rule = rows.TryGetValue(site.ExtensionId, out var row)
                    ? ToRule(row)
                    : _orderReturnStatusService.GetSuggestedRule(site.Code);

                return new WmsReturnClaimOrderStatusSettingResponse(
                    site.ExtensionId,
                    site.Name,
                    rule?.IsEnabled ?? false,
                    rule?.RequestedStatusCode,
                    rule?.PartialRequestedStatusCode,
                    rule?.ApprovedStatusCode,
                    rule?.RejectedStatusCode,
                    _orderReturnStatusService.GetStatuses(site.Code)
                        .Select(s => new WmsReturnClaimOrderStatusOption(s.Code, s.Name, s.IsReturnStatus))
                        .ToList());
            }).ToList();
        }

        /// <inheritdoc />
        public async Task ApplyAsync(
            Guid userId,
            Guid companyId,
            IReadOnlyCollection<SaveWmsReturnClaimOrderStatusSettingRequest> settings,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(settings);

            var sites = (await _orderTrackingLinkService.GetProvidersAsync(companyId, cancellationToken))
                .ToDictionary(site => site.ExtensionId);
            var rows = await _context.Set<WmsReturnClaimOrderStatusSetting>()
                .Where(s => s.CompanyId == companyId)
                .ToDictionaryAsync(s => s.ExtensionId, cancellationToken);
            var now = DateTime.UtcNow;

            foreach (var setting in settings.DistinctBy(s => s.ExtensionId))
            {
                var row = rows.GetValueOrDefault(setting.ExtensionId);

                // Hiç açılmamış site: ekrandaki öneriler seçim sayılmaz, satır açılmaz.
                if (row is null && !setting.IsEnabled)
                    continue;

                if (!sites.TryGetValue(setting.ExtensionId, out var site))
                    throw WmsErrors.OrderTrackingPanelSettingInvalid(
                        "Sipariş durumu ayarlanan site artık kullanılmıyor; sayfayı yenileyip tekrar deneyin.");

                var rule = Normalize(setting, site.Name, _orderReturnStatusService.GetStatuses(site.Code));
                if (row is null)
                {
                    row = new WmsReturnClaimOrderStatusSetting
                    {
                        Id = Guid.NewGuid(),
                        CompanyId = companyId,
                        ExtensionId = setting.ExtensionId,
                        CreatedUserId = userId,
                        CreatedDate = now
                    };
                    _context.Set<WmsReturnClaimOrderStatusSetting>().Add(row);
                }
                else if (ToRule(row) == rule)
                {
                    continue;
                }

                row.IsEnabled = rule.IsEnabled;
                row.RequestedStatusCode = rule.RequestedStatusCode;
                row.PartialRequestedStatusCode = rule.PartialRequestedStatusCode;
                row.ApprovedStatusCode = rule.ApprovedStatusCode;
                row.RejectedStatusCode = rule.RejectedStatusCode;
                row.LastUpdatedUserId = userId;
                row.UpdatedDate = now;
            }
        }

        /// <summary>
        /// Seçimleri sitenin durum listesiyle doğrular. Talep açılınca yalnız iade durumu seçilebilir
        /// (<see cref="OrderReturnStatusOption.IsReturnStatus"/>).
        /// </summary>
        private static OrderReturnStatusRule Normalize(
            SaveWmsReturnClaimOrderStatusSettingRequest setting,
            string siteName,
            IReadOnlyList<OrderReturnStatusOption> statuses)
        {
            if (statuses.Count == 0)
                throw WmsErrors.OrderTrackingPanelSettingInvalid(
                    $"{siteName} sitesinde sipariş durumu buradan değiştirilemiyor.");

            string? Code(string? value, bool isReturnStatusOnly)
            {
                if (string.IsNullOrWhiteSpace(value))
                    return null;

                var code = value.Trim();
                return statuses.Any(s => s.Code == code && (s.IsReturnStatus || !isReturnStatusOnly))
                    ? code
                    : throw WmsErrors.OrderTrackingPanelSettingInvalid($"{siteName} için seçilen sipariş durumu geçersiz.");
            }

            var rule = new OrderReturnStatusRule(
                setting.IsEnabled,
                Code(setting.RequestedStatusCode, isReturnStatusOnly: true),
                Code(setting.PartialRequestedStatusCode, isReturnStatusOnly: true),
                Code(setting.ApprovedStatusCode, isReturnStatusOnly: false),
                Code(setting.RejectedStatusCode, isReturnStatusOnly: false));

            var selected = rule.RequestedStatusCode ?? rule.PartialRequestedStatusCode
                ?? rule.ApprovedStatusCode ?? rule.RejectedStatusCode;
            if (rule.IsEnabled && selected is null)
                throw WmsErrors.OrderTrackingPanelSettingInvalid(
                    $"{siteName} için en az bir sipariş durumu seçin ya da ayarı kapatın.");

            return rule;
        }

        private static OrderReturnStatusRule ToRule(WmsReturnClaimOrderStatusSetting row) =>
            new(row.IsEnabled, row.RequestedStatusCode, row.PartialRequestedStatusCode,
                row.ApprovedStatusCode, row.RejectedStatusCode);
    }
}
