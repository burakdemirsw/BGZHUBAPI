namespace Storefront.Domain.Constants;

/// <summary>
/// dbo.StorefrontWidgets.ProductAlertChannel: "gelince haber ver" ve "fiyatı düşünce haber ver"in ziyaretçiye nasıl gideceği.
/// sms: yalnız SMS (varsayılan, bugüne kadarki davranış; SMS terminali zorunlu), email: yalnız e-posta (SMS terminali gerekmez,
/// platformun mail hesabından gider), both: ziyaretçi kartta seçer. Bir istek tek kanaldandır: numarası ya da adresi kayıtlıdır.
/// </summary>
public static class StorefrontProductAlertChannels
{
    public const string Sms = "sms";
    public const string Email = "email";
    public const string Both = "both";

    /// <summary>Küçük harfe çevirir; tanınmıyorsa null.</summary>
    public static string? Normalize(string? value)
        => value?.Trim().ToLowerInvariant() switch
        {
            Sms => Sms,
            Email => Email,
            Both => Both,
            _ => null,
        };

    /// <summary>SMS yolu açık; tanınmayan değer SMS sayılır (bugüne kadarki davranış).</summary>
    public static bool AllowsSms(string? channel) => Normalize(channel) is null or Sms or Both;

    public static bool AllowsEmail(string? channel) => Normalize(channel) is Email or Both;
}
