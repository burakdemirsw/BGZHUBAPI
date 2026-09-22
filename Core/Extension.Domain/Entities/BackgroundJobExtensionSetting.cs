using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Arka plan işi parametresi ile extension ayar tanımı arasındaki bağ (çapraz tablo). Bağlı parametrenin değeri
    /// şirket bazında, o extension'daki ayarın şirket değeriyle ezilir. Bağ Id ile kurulur; kod ayar anahtarını
    /// metin olarak aramaz. Örnek: MARKETPLACE_QUESTION_SYNC.IsCompanySyncEnabled ↔ trendyol.question_sync_enabled.
    /// </summary>
    public class BackgroundJobExtensionSetting : BaseEntity
    {
        public Guid BackgroundJobSettingDefinitionId { get; set; }
        public Guid ExtensionSettingDefinitionId { get; set; }

        public virtual BackgroundJobSettingDefinition BackgroundJobSettingDefinition { get; set; } = null!;
        public virtual ExtensionSettingDefinition ExtensionSettingDefinition { get; set; } = null!;
    }
}
