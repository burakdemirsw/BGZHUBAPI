using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class AiProviderSetting : BaseEntity
    {
        public Guid AiProviderId { get; set; }
        public Guid SettingId { get; set; }
        public virtual AiProvider AiProvider { get; set; }
        public virtual AiSetting AiSetting { get; set; }
    }
}
