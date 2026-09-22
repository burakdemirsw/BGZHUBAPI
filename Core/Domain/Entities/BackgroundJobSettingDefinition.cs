using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Bir arka plan işinin hangi parametreleri aldığını tanımlar (ExtensionSettingDefinition deseni). Her işin
    /// kendi parametre seti vardır; anahtar işin options property adıdır. Değer <see cref="BackgroundJobSetting"/>'te
    /// tutulur; değer yoksa <see cref="DefaultValue"/> geçerlidir. Pasif tanım yok sayılır (appsettings değeri geçerli olur).
    /// </summary>
    public class BackgroundJobSettingDefinition : BaseEntity
    {
        public Guid BackgroundJobId { get; set; }
        public string Key { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public string? Description { get; set; }

        /// <summary>int, decimal, bool, string — değer yazılırken bu tipe göre doğrulanır.</summary>
        public string DataType { get; set; } = "string";

        /// <summary>Paneldeki giriş biçimi (number, switch, text).</summary>
        public string InputType { get; set; } = "text";

        public bool IsRequired { get; set; }
        public string? DefaultValue { get; set; }

        /// <summary>Sayısal tiplerde alt/üst sınır (dahil).</summary>
        public string? MinValue { get; set; }
        public string? MaxValue { get; set; }

        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;

        public virtual BackgroundJob BackgroundJob { get; set; } = null!;
        public virtual ICollection<BackgroundJobSetting> Settings { get; set; } = [];
    }
}
