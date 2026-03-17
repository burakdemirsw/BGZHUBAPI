using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Müşteri-Segment ilişki tablosu (N:N)
    /// </summary>
    public class CustomerSegment : BaseEntity
    {
        public Guid CustomerId { get; set; }
        public Guid SegmentId { get; set; }

        // Navigation
        public virtual Customer? Customer { get; set; }
        public virtual Segment? Segment { get; set; }
    }
}
