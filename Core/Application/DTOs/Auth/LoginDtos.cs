#nullable enable

using System;

namespace Application.DTOs.Auth;

/// <summary>E-postaya gönderilen giriş kodunun bilgisi; kodun kendisini taşımaz.</summary>
/// <param name="ChallengeId">Yarım kalan girişin kimliği; kodla birlikte geri gönderilir.</param>
/// <param name="MaskedEmail">Kodun gittiği adres, gizlenmiş (a***@firma.com).</param>
/// <param name="ExpiresInSeconds">Kodun geçerliliğinin bitmesine kalan süre.</param>
/// <param name="ResendAfterSeconds">Yeni kod istenebilmesi için kalan süre.</param>
public sealed record TwoFactorChallengeResponse(Guid ChallengeId, string MaskedEmail, int ExpiresInSeconds, int ResendAfterSeconds);

/// <summary>
/// E-posta / şifre girişinin sonucu: ya oturum açılmıştır (<see cref="Session"/>) ya da e-postadaki kod beklenir
/// (<see cref="TwoFactor"/>). İkisinden yalnız biri doludur.
/// </summary>
public sealed record LoginResult(LoginSession? Session, TwoFactorChallengeResponse? TwoFactor);

/// <summary>Açılmış oturum. LoginFlow: şirkete özel giriş akışının kodu (<c>Companies.LoginFlowCode</c>); çoğu şirkette boştur.</summary>
public sealed record LoginSession(
    Domain.Entities.Token Token, Domain.Entities.User User, Domain.Entities.Subscription? Subscription, string? LoginFlow = null);
