using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>dbo.StorefrontChatSessionLabels — sohbete verilen etiket; sohbet + etiket benzersizdir.</summary>
public class StorefrontChatSessionLabel : BaseEntity
{
    public Guid SessionId { get; set; }
    public Guid LabelId { get; set; }
}
