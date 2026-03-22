using System;
using Domain.Entities.Common;

namespace Domain.Entities;

/// <summary>
/// Mahalle entity'si. İlçeye bağlı mahalle bilgisini tutar.
/// SQL tablo: dbo.Neighbourhoods
/// </summary>
public class Neighbourhood : BaseEntity
{
    public Guid DistrictId { get; set; }
    public string Name { get; set; } = default!;
    public bool IsActive { get; set; }

    public virtual District District { get; set; } = default!;
}
