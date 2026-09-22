using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Çiçeksepeti iade / değişim siparişleri listeleme parametreleri (POST /Order/getcanceledorders).
/// Tarih verilmezse son 1 ay döner; aralık en fazla 1 ay. Sipariş tarihi (StartDate/EndDate) ile iptal-iade tarihi
/// (CancellationStartDate/CancellationEndDate) birlikte gönderilemez.
/// </summary>
/// <param name="OrderItemStatusId">
/// 20 İade Süreci Başladı, 21 İade Kargoda, 22 İade Tedarikçide, 23 İade Tedarikçi Onayı Bekliyor.
/// Müşteriye geri gönderilecek iadeler için 1 + iptal-iade tarih aralığı kullanılır.
/// </param>
/// <param name="Page">0 tabanlı sayfa numarası.</param>
/// <param name="PageSize">Sayfa boyutu.</param>
/// <param name="StartDate">Sipariş oluşma tarihi başlangıcı.</param>
/// <param name="EndDate">Sipariş oluşma tarihi bitişi.</param>
/// <param name="CancellationStartDate">İptal/iade tarihi başlangıcı; verilirse sonuç statüden bağımsız döner.</param>
/// <param name="CancellationEndDate">İptal/iade tarihi bitişi.</param>
public sealed record CicekSepetiClaimQuery(
    int? OrderItemStatusId = null,
    int Page = 0,
    int PageSize = 50,
    DateTime? StartDate = null,
    DateTime? EndDate = null,
    DateTime? CancellationStartDate = null,
    DateTime? CancellationEndDate = null);

/// <summary>
/// İade siparişi teslim alındı bildirimi (POST /Order/refundprocessstartreceivedprocess).
/// Yalnızca "İade Süreci Başlatıldı" durumundaki siparişler için; sipariş "İade Tedarikçide" durumuna geçer.
/// </summary>
/// <param name="OrderItemIds">Teslim alınan iadelerin alt sipariş numaraları.</param>
public sealed record CicekSepetiRefundReceivedRequest(IReadOnlyList<long>? OrderItemIds = null);
