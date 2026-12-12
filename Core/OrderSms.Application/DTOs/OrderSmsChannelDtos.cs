using System;
using System.Collections.Generic;

namespace OrderSms.Application.DTOs;

/// <summary>Sipariş kaynağı ve o kaynağın siparişlerine SMS gidip gitmediği.</summary>
/// <param name="ChannelKey">Kaynağın anahtarı; kaydederken gönderilir.</param>
/// <param name="IsMarketplace">Pazaryeri mi (Trendyol, Hepsiburada …).</param>
/// <param name="IsKnown">Uygulamanın tanıdığı kaynak mı; false ise siparişlerde ilk kez görülmüş yeni bir kaynaktır.</param>
/// <param name="IsDecided">Şirket bu kaynak için karar verdi mi; false ise varsayılan geçerlidir.</param>
/// <param name="LastSeenDate">Bu kaynaktan bir siparişin en son değerlendirildiği an (UTC); hiç görülmediyse null.</param>
public sealed record OrderSmsChannelResponse(
    string ChannelKey,
    string ChannelName,
    bool IsMarketplace,
    bool IsKnown,
    bool IsDecided,
    bool IsSmsEnabled,
    DateTime? LastSeenDate);

/// <summary>Seçili e-ticaret sitesinin sipariş kaynakları; site seçilmediyse SourceCompanyExtensionId null ve liste boştur.</summary>
public sealed record OrderSmsChannelsResponse(
    Guid? SourceCompanyExtensionId,
    string? SourceName,
    List<OrderSmsChannelResponse> Channels);

/// <summary>Kaynağın siparişlerine SMS'i açar / kapatır.</summary>
public sealed record SaveOrderSmsChannelRequest(
    string ChannelKey,
    bool IsSmsEnabled);
