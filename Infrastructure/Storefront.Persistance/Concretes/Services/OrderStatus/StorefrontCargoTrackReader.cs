using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Cargo;
using Extension.Application.Services.Cargo;
using OrderTracking.Application.DTOs;
using Storefront.Application.DTOs.Chat;
using Storefront.Domain.Entities;

namespace Storefront.Persistance.Concretes.Services.OrderStatus;

/// <summary>
/// Sohbette gösterilen siparişlerin kargo hareketleri. Hareket yalnız takip numarası olan, kargodaki ya da teslim edilmiş
/// siparişte ve sitedeki kargo firması Kargo Eşleme'de hareket sorgusu olan bir kargoya eşlendiyse okunur
/// (<see cref="IOrderCargoTrackingService"/>). Siparişler sırayla sorulur: eşleme okuması isteğin veritabanı bağlamını, kargo
/// isteği isteğin log bağlamını paylaşır, aynı anda çalıştırılamaz. Bir siparişte kargo firması cevap vermezse kalan siparişler
/// de sorulmadan "şu an alınamıyor" gösterilir; sohbet her sipariş için yeniden beklemez.
/// </summary>
public class StorefrontCargoTrackReader(IOrderCargoTrackingService cargoTracking)
{
    /// <summary>Kartta gösterilen en fazla hareket (en yeniler).</summary>
    private const int MaxMovements = 15;

    private static readonly CultureInfo TurkishCulture = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Sipariş numarası → kargo hareketleri; hareketi okunmayan sipariş sözlükte yoktur.</summary>
    public async Task<IReadOnlyDictionary<string, StorefrontOrderCargoTrack>> ReadAsync(
        StorefrontWidget widget, IReadOnlyList<OrderTrackingProviderOrder> orders, CancellationToken cancellationToken)
    {
        var tracks = new Dictionary<string, StorefrontOrderCargoTrack>(StringComparer.OrdinalIgnoreCase);
        var isCargoDown = false;

        foreach (var order in orders.Where(o => o.State is OrderTrackingOrderState.InProgress or OrderTrackingOrderState.Delivered
                                                && !string.IsNullOrWhiteSpace(o.CargoTrackingNumber)))
        {
            if (tracks.ContainsKey(order.OrderNumber))
                continue;

            if (isCargoDown)
            {
                tracks[order.OrderNumber] = new StorefrontOrderCargoTrack(true, []);
                continue;
            }

            var shipment = new OrderCargoShipment(order.OrderNumber, order.CargoTrackingNumber, order.CargoCompanyCode);
            var tracking = await cargoTracking.GetTrackingAsync(widget.CompanyId, widget.CompanyExtensionId, shipment, cancellationToken);
            if (tracking is null)
                continue;

            tracks[order.OrderNumber] = ToCard(tracking);
            isCargoDown = tracking.IsQueryFailed;
        }

        return tracks;
    }

    private static StorefrontOrderCargoTrack ToCard(OrderCargoTracking tracking) => new(
        tracking.IsQueryFailed,
        tracking.Movements
            .Where(m => !string.IsNullOrWhiteSpace(m.Status))
            .Reverse()
            .Take(MaxMovements)
            .Select(m => new StorefrontOrderCargoMovement(
                StatusText(m.Status!),
                m.EventDate ?? m.DeliveryDate,
                PlaceText(m.Location),
                m.DeliveryDate is not null || !string.IsNullOrWhiteSpace(m.DeliveredTo)))
            .ToList());

    /// <summary>Firmalar durumu büyük harfle yazar ("TESLİM EDİLDİ"); kartta "Teslim Edildi" olarak görünür.</summary>
    private static string StatusText(string status) => TurkishCulture.TextInfo.ToTitleCase(status.Trim().ToLower(TurkishCulture));

    private static string? PlaceText(string? location)
        => string.IsNullOrWhiteSpace(location) ? null : TurkishCulture.TextInfo.ToTitleCase(location.Trim().ToLower(TurkishCulture));
}
