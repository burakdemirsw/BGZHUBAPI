using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class AiAssistant : BaseEntity
    {
        public Guid IntegrationId { get; set; }
        public Guid UserId { get; set; }
        public string Name { get; set; }
        public string? Slug { get; set; }
        public string Provider { get; set; }
        public string Model { get; set; }
        public string SystemPrompt { get; set; }
        public decimal Temperature { get; set; }
        public decimal TopP { get; set; }
        public int? MaxOutputTokens { get; set; }
        public string? Meta { get; set; }
        public bool IsActive { get; set; }
        public bool IsVisible { get; set; }
        public bool IsBlocked { get; set; }

        public virtual Integration Application { get; set; }
        public virtual User User { get; set; }
    }
}
