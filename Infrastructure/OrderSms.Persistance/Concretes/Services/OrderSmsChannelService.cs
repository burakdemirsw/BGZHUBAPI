using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OrderSms.Application.DTOs;
using OrderSms.Application.Repositories;
using OrderSms.Application.Services;
using OrderSms.Domain.Entities;
using OrderSms.Domain.Exceptions;
using OrderSms.Persistance.Concretes.Services.Common;

namespace OrderSms.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class OrderSmsChannelService(
    IOrderSmsReferenceRepository referenceRepository,
    IOrderSmsRepository<OrderSmsSetting> settingRepository,
    IOrderSmsRepository<OrderSmsProviderChannel> channelRepository,
    IOrderSmsRepository<OrderSmsChannelSetting> channelSettingRepository,
    ILogger<OrderSmsChannelService> logger) : IOrderSmsChannelService
{
    /// <inheritdoc />
    public async Task<OrderSmsChannelsResponse> GetAllAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var source = await referenceRepository.GetSelectedSourceAsync(settingRepository, companyId, cancellationToken);
        if (source is null)
            return new OrderSmsChannelsResponse(null, null, []);

        var definitions = await GetDefinitions(source.ProviderCode).ToListAsync(cancellationToken);
        var settings = await channelSettingRepository
            .GetWhere(s => s.SourceCompanyExtensionId == source.CompanyExtensionId, tracking: false)
            .ToListAsync(cancellationToken);

        var channels = OrderSmsChannelList.Build(definitions, settings).Select(ToResponse).ToList();
        return new OrderSmsChannelsResponse(source.CompanyExtensionId, source.Name, channels);
    }

    /// <inheritdoc />
    public async Task<OrderSmsChannelResponse> SaveAsync(Guid userId, SaveOrderSmsChannelRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var source = await referenceRepository.GetSelectedSourceAsync(settingRepository, companyId, cancellationToken)
                     ?? throw OrderSmsErrors.SourceNotSelected;

        var key = OrderSmsChannelKey.Normalize(request.ChannelKey);
        var definition = await GetDefinitions(source.ProviderCode)
            .FirstOrDefaultAsync(c => c.ChannelKey == key, cancellationToken);
        var setting = await FindSettingAsync(source.CompanyExtensionId, key, cancellationToken);

        // Yalnız listedeki kaynak değiştirilir: bilinen ya da bir siparişte görülmüş.
        if (setting is null && definition is null)
            throw OrderSmsErrors.ChannelNotFound;

        var now = DateTime.UtcNow;
        var isNew = setting is null;
        if (setting is null)
        {
            setting = new OrderSmsChannelSetting
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                SourceCompanyExtensionId = source.CompanyExtensionId,
                ChannelKey = key,
                ChannelName = definition!.ChannelName,
                CreatedDate = now,
            };
            await channelSettingRepository.AddAsync(setting);
        }

        Apply(setting, request.IsSmsEnabled, userId, now);
        try
        {
            await channelSettingRepository.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (isNew)
        {
            // Gönderim akışı aynı kaynağın satırını bu arada açtıysa (tekil indeks) karar o satıra yazılır.
            channelSettingRepository.Remove(setting);
            setting = await FindSettingAsync(source.CompanyExtensionId, key, cancellationToken);
            if (setting is null)
                throw;

            logger.LogDebug(ex, "E-Ticaret SMS: sipariş kaynağı bu arada açılmış, karar o satıra yazılıyor. Key={Key}", key);
            Apply(setting, request.IsSmsEnabled, userId, now);
            await channelSettingRepository.SaveChangesAsync();
        }

        logger.LogInformation(
            "E-Ticaret SMS sipariş kaynağı kaydedildi. CompanyId={CompanyId}, Key={Key}, IsSmsEnabled={IsSmsEnabled}, UserId={UserId}",
            companyId, key, request.IsSmsEnabled, userId);

        return ToResponse(OrderSmsChannelList.Resolve(key, null, definition, setting));
    }

    private IQueryable<OrderSmsProviderChannel> GetDefinitions(string providerCode)
        => channelRepository.GetWhere(c => c.ProviderCode == providerCode && c.IsActive, tracking: false);

    private Task<OrderSmsChannelSetting?> FindSettingAsync(Guid sourceId, string key, CancellationToken cancellationToken)
        => channelSettingRepository
            .GetWhere(s => s.SourceCompanyExtensionId == sourceId && s.ChannelKey == key)
            .FirstOrDefaultAsync(cancellationToken);

    private static void Apply(OrderSmsChannelSetting setting, bool isSmsEnabled, Guid userId, DateTime now)
    {
        setting.IsSmsEnabled = isSmsEnabled;
        setting.LastUpdatedUserId = userId;
        setting.UpdatedDate = now;
    }

    private static OrderSmsChannelResponse ToResponse(OrderSmsChannel channel) => new(
        channel.Key,
        channel.Name,
        channel.IsMarketplace,
        channel.IsKnown,
        channel.IsDecided,
        channel.IsSmsEnabled,
        channel.LastSeenDate);
}
