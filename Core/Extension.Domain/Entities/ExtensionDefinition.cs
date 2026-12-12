using System.Collections.Generic;
using Ai.Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    public class ExtensionDefinition : BaseEntity
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;

        /// <summary>dbo.ExtensionCategories (Code) — kategori adı burada metin olarak tutulmaz.</summary>
        public string CategoryCode { get; set; } = string.Empty;

        public string? PhotoUrl { get; set; }
        public string? Mention { get; set; }
        public bool IsActive { get; set; } = true;

        /// <summary>AI Sohbet'in "Neler yapabilirim?" panelinde eklentinin kısa özeti</summary>
        public string? ChatSummary { get; set; }

        /// <summary>AI Sohbet'in "Neler yapabilirim?" panelinde özellik listesinin altındaki not</summary>
        public string? ChatNote { get; set; }

        public virtual ExtensionCategory Category { get; set; } = null!;

        /// <summary>Bağlantı tipleri (API, Webhook, MCP ...); bir eklentinin birden çok tipi olabilir.</summary>
        public virtual ICollection<ExtensionDefinitionType> Types { get; set; } = [];
        public virtual ICollection<CompanyExtension> CompanyExtensions { get; set; } = [];
        public virtual ICollection<ExtensionSettingDefinition> SettingDefinitions { get; set; } = [];
        public virtual ICollection<ExtensionFunctionTool> FunctionTools { get; set; } = [];
        public virtual ICollection<ExtensionChatFeature> ChatFeatures { get; set; } = [];
        public virtual ICollection<AiKnowledge> AiKnowledges { get; set; } = [];
        public virtual ICollection<ConversationMessageExtension> ConversationMessageExtensions { get; set; } = [];
    }
}
