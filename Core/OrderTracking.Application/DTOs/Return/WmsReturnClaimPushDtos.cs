using System;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// Sipariş Takip &amp; İade uygulamasının telefon bildirimi tipleri (dbo.PushNotificationTypes.Code). Tipler
/// OrderTrackingPushNotificationTypeProvider'da tanımlıdır; şirket Bildirim Ayarları'ndan aç / kapatır.
/// </summary>
public static class OrderTrackingPushTypes
{
    /// <summary>Uygulama Tanımları'ndaki uygulama kodu.</summary>
    public const string AppCode = "ORDER_TRACKING";

    /// <summary>Bildirimi alacak kullanıcının rolünde olması gereken menü (İade Talepleri).</summary>
    public const string ClaimsMenuUrl = "/otp/claims";

    /// <summary>Müşteri iade talebi açtı.</summary>
    public const string NewClaim = "OTP_NEW_CLAIM";
}

/// <summary>Müşterinin açtığı iade talebi; bildirimin konusu.</summary>
/// <param name="CompanyId">Talebin şirketi.</param>
/// <param name="ClaimId">Talep (bildirime dokununca detayı açılır).</param>
/// <param name="ClaimNumber">Talep numarası (ör. 1-RC-125).</param>
/// <param name="OrderNumber">Siparişin numarası.</param>
/// <param name="ReturnReasonCode">İade nedeni kodu; adı bildirimde şirketin tanımından okunur.</param>
/// <param name="ItemCount">İade edilen toplam adet.</param>
/// <param name="CargoFailed">İade kargosu kargo firmasında açılamadı.</param>
/// <param name="SmsFailed">Müşteriye "talebiniz alındı" SMS'i gidemedi.</param>
/// <param name="ApprovalRuleName">Talebi kendiliğinden onaylayan kural; personelin kararını bekleyen talepte null.</param>
public sealed record WmsReturnClaimCreatedPush(
    Guid CompanyId,
    Guid ClaimId,
    string ClaimNumber,
    string OrderNumber,
    string? ReturnReasonCode,
    int ItemCount,
    bool CargoFailed,
    bool SmsFailed,
    string? ApprovalRuleName = null);
