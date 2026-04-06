using System;

namespace Domain.Enums;

/// <summary>
/// Sabit CustomerType kayıtlarının ID'leri.
/// Bu değerler DB'deki CustomerTypes tablosundaki seed data ile eşleşmelidir.
/// </summary>
public static class CustomerTypeDefaults
{
    /// <summary>
    /// Varsayılan müşteri türü (webhook, entegrasyon vb. ile gelen gerçek müşteriler).
    /// </summary>
    public static readonly Guid Def = Guid.Parse("ef46015b-4552-4f25-bf95-309e113f7863");

    /// <summary>
    /// Test müşteri türü (register sırasında otomatik oluşturulan test müşterileri).
    /// </summary>
    public static readonly Guid Test = Guid.Parse("7c56580d-3452-460e-aa40-544a96f2d357");
}
