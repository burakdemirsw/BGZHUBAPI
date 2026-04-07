using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class CompanySetting : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public bool IsTwoFactorAuthEnabled { get; set; }
        public bool IsAutoReplyEnabled { get; set; }
        public bool IsUseWorkHours { get; set; }
        public TimeSpan? WorkHoursStart { get; set; }
        public TimeSpan? WorkHoursEnd { get; set; }

        // Navigation
        public virtual Company Company { get; set; }
    }
}
