using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities;

/// <summary>
/// Şirketin bir AI aracı için kendi seçimi: araç şirketin sohbetinde kullanılsın mı. Kayıt yoksa aracın
/// <see cref="ExtensionFunctionTool.IsAllowedByDefault"/> değeri geçerlidir. Araç genel olarak kapalıysa
/// (<see cref="ExtensionFunctionTool.IsActive"/> = false) şirketin seçimi ne olursa olsun kullanılmaz.
/// </summary>
public class CompanyExtensionToolPermission : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid ExtensionFunctionToolId { get; set; }
    public bool IsAllowed { get; set; }

    public virtual Company Company { get; set; } = null!;
    public virtual ExtensionFunctionTool Tool { get; set; } = null!;
}
