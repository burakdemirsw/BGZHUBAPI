using System;

namespace OrderTracking.Application.DTOs.Return;

/// <summary>
/// İade talebinin kalıcı silme isteği. Satırlar ve kargo gönderisi kayıtları belgeyle birlikte silinir;
/// açık kargo gönderisi olan talep silinmez, önce iptal edilmelidir.
/// </summary>
public sealed record WmsReturnClaimDeleteRequest(
    Guid CompanyId,
    string ClaimNumber);
