using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class AiSetting : BaseEntity
    {
        public string SettingDescription { get; set; }
        public string? Definition { get; set; }
        public string? Value { get; set; }
        public bool IsBlocked { get; set; }
        public virtual ICollection<AiProviderSetting> AiProviderSettings { get; set; }
    }
}
