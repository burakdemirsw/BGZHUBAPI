using Domain.Entities.Common;

namespace OrderSms.Domain.Entities;

/// <summary>
/// dbo.OrderSmsProviderChannels — e-ticaret sitesinin bilinen sipariş kaynakları (kod tablosu, şirketten bağımsız):
/// sitenin kendisi, mobil uygulaması, siteye sipariş aktaran pazaryerleri. Şirket her kaynakta SMS'i açıp kapatır
/// (<see cref="OrderSmsChannelSetting"/>). Yeni kaynak eklemek kod değil satır eklemektir. Tekillik:
/// (ProviderCode, ChannelKey).
/// </summary>
public class OrderSmsProviderChannel : BaseEntity
{
    /// <summary>dbo.ExtensionDefinitions.Code (küçük harf), ör. ticimax.</summary>
    public string ProviderCode { get; set; } = string.Empty;

    /// <summary>Kaynağın karşılaştırma anahtarı (küçük harf, boşluksuz, Türkçe karaktersiz), ör. ticimaxweb.</summary>
    public string ChannelKey { get; set; } = string.Empty;

    /// <summary>Panelde görünen ad.</summary>
    public string ChannelName { get; set; } = string.Empty;

    public bool IsMarketplace { get; set; }

    /// <summary>Şirket bu kaynak için karar vermediyse SMS gider mi; pazaryerlerinde false.</summary>
    public bool IsSmsEnabledByDefault { get; set; }

    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;
}
