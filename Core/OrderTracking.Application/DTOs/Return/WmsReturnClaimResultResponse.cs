using System;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// İade talebi açıldığında müşteriye gösterilen özet: takip kodu, paketi hangi kargoya,
/// hangi müşteri numarasıyla, hangi tarihe kadar vereceği.
///
/// Talebin geçerlilik süresi iki alanla döner: <paramref name="ValidUntil"/> son tarih,
/// <paramref name="ValidDayLimit"/> ise şirket ayarındaki gün sayısıdır
/// (<c>return_claim_valid_day_limit</c>, varsayılan 15) — ekranda "… gün içinde" metni bundan kurulur.
///
/// Kargo gönderisi talebi kesmez: firma gönderiyi açamazsa talep yine oluşur,
/// <paramref name="IsCargoCreated"/> false döner ve sebebi <paramref name="CargoErrorMessage"/>'dadır.
/// Bu durumda müşteri paketi firmanın anlaşmalı gönderi numarasıyla
/// (<paramref name="CargoCustomerNo"/>) şubeye teslim eder.
///
/// Talep açıldıktan sonra müşteriye bilgilendirme SMS'i gider (<c>return_claim_created_sms</c> şablonu).
/// SMS de talebi kesmez: gönderilemezse <paramref name="IsSmsSent"/> false döner, sebebi <paramref name="SmsError"/>'dadır.
/// Şirket bu SMS'i kapattıysa (<c>return_claim_created_sms_enabled</c>) false döner, sebep boştur.
/// </summary>
/// <param name="IsApproved">Talep şirketin otomatik onay kuralına uydu ve hemen onaylandı.</param>
public sealed record WmsReturnClaimResultResponse(
    string ReturnCode,
    string? CargoCompanyName,
    string? CargoCustomerNo,
    string? CargoAccountTitle,
    DateTime ValidUntil,
    int ValidDayLimit,
    bool IsCargoCreated,
    WmsReturnClaimCargoResultResponse? Cargo,
    string? CargoErrorMessage,
    bool IsSmsSent,
    string? MaskedPhone,
    string? SmsError,
    bool IsApproved);
