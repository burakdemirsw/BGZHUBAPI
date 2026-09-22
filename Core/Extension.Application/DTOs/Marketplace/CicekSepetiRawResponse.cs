using System.Text.Json;

namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// Yanıt şeması belgelenmemiş Çiçeksepeti yazma / okuma uçlarının sonucu (fatura gönderimi, soru cevaplama, işlem türleri).
/// Çiçeksepeti gövdesiz 200 dönebildiği için yanıt varsa ham JSON olarak taşınır.
/// </summary>
/// <param name="Success">Çiçeksepeti 2xx döndüyse true.</param>
/// <param name="Response">Yanıt gövdesi; boşsa veya JSON değilse null.</param>
public sealed record CicekSepetiRawResponse(bool Success, JsonElement? Response);
