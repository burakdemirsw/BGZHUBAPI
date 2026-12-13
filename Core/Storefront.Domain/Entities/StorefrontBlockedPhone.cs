using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontBlockedPhones — şirketin sohbete yazmasını istemediği cep telefonları. Panelden elle eklenir ya da sohbette
/// "Kişiyi engelle" denince yazılır; sohbetteki <see cref="StorefrontChatSession.IsBlocked"/> bu listeden çıkar.
/// </summary>
public class StorefrontBlockedPhone : BaseEntity
{
    public Guid CompanyId { get; set; }
    /// <summary>5XXXXXXXXX; şirkette benzersizdir.</summary>
    public string Phone { get; set; } = string.Empty;
    /// <summary>Neden engellendiği; yalnız panelde görünür.</summary>
    public string? Note { get; set; }
    public Guid? CreatedByUserId { get; set; }
}
