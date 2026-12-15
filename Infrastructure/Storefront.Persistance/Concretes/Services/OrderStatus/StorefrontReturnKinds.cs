using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.OrderStatus;

/// <summary>
/// Sohbetten açılabilecek talep: iade (para iadesi, hediye çeki gibi değişim dışındaki işlemler), değişim (yerine başka beden /
/// renk) ya da ikisi. Mağaza ikisini ayrı açar (<see cref="StorefrontWidget.IsOrderReturnEnabled"/>,
/// <see cref="StorefrontWidget.IsOrderExchangeEnabled"/>); ziyaretçiye ve modele yazılan metinler açık olana göre buradan kurulur.
/// </summary>
internal static class StorefrontReturnKinds
{
    /// <summary>İşlem bu mağazada sohbetten istenebilir mi.</summary>
    public static bool Allows(StorefrontWidget widget, bool isExchange)
        => isExchange ? widget.IsOrderExchangeEnabled : widget.IsOrderReturnEnabled;

    /// <summary>Cümle içinde: "iade ya da değişim", "iade" ya da "değişim".</summary>
    public static string Name(StorefrontWidget widget) => Pick(widget, "iade ya da değişim", "iade", "değişim");

    /// <summary>Cümle başında: "İade ya da değişim", "İade" ya da "Değişim".</summary>
    public static string Title(StorefrontWidget widget) => Pick(widget, "İade ya da değişim", "İade", "Değişim");

    /// <summary>Sipariş kartındaki düğmenin ve formun başlığı.</summary>
    public static string RequestLabel(StorefrontWidget widget) => Pick(widget, "İade / değişim talebi", "İade talebi", "Değişim talebi");

    private static string Pick(StorefrontWidget widget, string both, string returnOnly, string exchangeOnly)
        => (widget.IsOrderReturnEnabled, widget.IsOrderExchangeEnabled) switch
        {
            (true, true) => both,
            (false, true) => exchangeOnly,
            _ => returnOnly,
        };
}
