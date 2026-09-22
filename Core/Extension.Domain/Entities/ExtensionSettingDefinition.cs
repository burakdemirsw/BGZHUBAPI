using System;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    public class ExtensionSettingDefinition : BaseEntity
    {
        public Guid ExtensionId { get; set; }
        public string Key { get; set; } = string.Empty;

        /// <summary>dbo.ExtensionSettingCategories (Code) — alanın paneldeki grubu (connection, automation ...).</summary>
        public string CategoryCode { get; set; } = ExtensionSettingCategoryCodes.Connection;

        public string DisplayName { get; set; } = string.Empty;
        public string InputType { get; set; } = "text";
        public bool IsRequired { get; set; }
        public string? Placeholder { get; set; }
        public string? DefaultValue { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;

        public virtual ExtensionDefinition Extension { get; set; } = null!;
        public virtual ExtensionSettingCategory Category { get; set; } = null!;
    }
}
