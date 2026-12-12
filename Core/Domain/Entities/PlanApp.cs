using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>Paketin içindeki uygulama (dbo.PlanApps). Kod, Uygulama Tanımları'ndaki koddur (ör. ORDER_SMS).</summary>
    public class PlanApp : BaseEntity
    {
        public Guid PlanId { get; set; }
        public string AppCode { get; set; } = string.Empty;

        public virtual Plan? Plan { get; set; }
    }
}
