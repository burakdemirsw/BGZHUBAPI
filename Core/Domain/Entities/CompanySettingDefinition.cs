using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Şirketlerin sahip olabileceği bir ayarı tanımlar (ExtensionSettingDefinition deseni). Değer şirket bazında
    /// <see cref="CompanySetting"/>'te tutulur; değer yoksa <see cref="DefaultValue"/> geçerlidir. Pasif tanım yok sayılır.
    /// Yeni ayar eklemek kod değil satır eklemektir; runtime'ın okuduğu anahtarlar <see cref="CompanySettingKeys"/>'tedir.
    /// </summary>
    public class CompanySettingDefinition : BaseEntity
    {
        public string Key { get; set; } = string.Empty;

        /// <summary>dbo.CompanySettingCategories (Code) — alanın paneldeki grubu.</summary>
        public string CategoryCode { get; set; } = string.Empty;

        public string DisplayName { get; set; } = string.Empty;
        public string? Description { get; set; }

        /// <summary>int, decimal, bool, string, time — değer yazılırken bu tipe göre doğrulanır.</summary>
        public string DataType { get; set; } = CompanySettingDataTypes.String;

        /// <summary>Paneldeki giriş biçimi (number, switch, text, time).</summary>
        public string InputType { get; set; } = "text";

        public bool IsRequired { get; set; }
        public string? Placeholder { get; set; }
        public string? DefaultValue { get; set; }

        /// <summary>Sayısal tiplerde alt/üst sınır (dahil).</summary>
        public string? MinValue { get; set; }
        public string? MaxValue { get; set; }

        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;

        public virtual CompanySettingCategory Category { get; set; } = null!;
        public virtual ICollection<CompanySetting> Settings { get; set; } = [];
    }
}
