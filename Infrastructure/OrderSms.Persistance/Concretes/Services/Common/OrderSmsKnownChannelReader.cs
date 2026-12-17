using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using OrderSms.Application.Repositories;
using OrderSms.Domain.Entities;

namespace OrderSms.Persistance.Concretes.Services.Common;

/// <summary>
/// Sitenin bilinen sipariş kaynakları: dbo.OrderSmsProviderChannels ve Web Sitesi AI Asistanı'nın siparişleri için firmanın
/// seçtiği kaynak. Seçilen ad tabloda yoksa asistanın varsayılan kaynağı ("bgzhub") gibi davranır: firma ona SMS'i
/// kapatmadıysa açıktır. Böylece kaynağın adını değiştirmek asistanın siparişlerinde SMS'i kesmez.
/// </summary>
public sealed class OrderSmsKnownChannelReader(
    IOrderSmsRepository<OrderSmsProviderChannel> channelRepository,
    IOrderSmsRepository<OrderSmsChannelSetting> channelSettingRepository,
    IOrderSmsReferenceRepository referenceRepository)
{
    /// <summary>Asistanın varsayılan kaynağının anahtarı (TicimaxStorefrontOrderGateway: "BGZHUB").</summary>
    private const string AssistantChannelKey = "bgzhub";

    public async Task<List<OrderSmsProviderChannel>> GetAsync(string providerCode, Guid sourceCompanyExtensionId, CancellationToken cancellationToken = default)
    {
        var channels = await channelRepository
            .GetWhere(c => c.ProviderCode == providerCode && c.IsActive, tracking: false)
            .ToListAsync(cancellationToken);

        // Seçilen kaynak zaten biliniyorsa (ör. TicimaxWeb) onun kuralı geçerlidir.
        var sourceName = await referenceRepository.GetAssistantOrderSourceAsync(sourceCompanyExtensionId, cancellationToken);
        var key = OrderSmsChannelKey.Normalize(sourceName);
        if (key == OrderSmsChannelKey.Unspecified || channels.Any(c => string.Equals(c.ChannelKey, key, StringComparison.OrdinalIgnoreCase)))
            return channels;

        var assistantChannel = channels.FirstOrDefault(c => c.ChannelKey == AssistantChannelKey);
        var assistantDecision = await channelSettingRepository
            .GetWhere(s => s.SourceCompanyExtensionId == sourceCompanyExtensionId && s.ChannelKey == AssistantChannelKey, tracking: false)
            .Select(s => s.IsSmsEnabled)
            .FirstOrDefaultAsync(cancellationToken);

        channels.Add(new OrderSmsProviderChannel
        {
            ProviderCode = providerCode,
            ChannelKey = key,
            ChannelName = $"Web Sitesi AI Asistanı ({sourceName!.Trim()})",
            IsSmsEnabledByDefault = assistantDecision ?? assistantChannel?.IsSmsEnabledByDefault ?? true,
            SortOrder = assistantChannel?.SortOrder ?? 0,
        });
        return channels;
    }
}
