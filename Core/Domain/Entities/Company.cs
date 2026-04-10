using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Şirket bilgileri
    /// </summary>
    public class Company : BaseEntity
    {
        public string Name { get; set; } = string.Empty;
        public string? TaxNumber { get; set; }
        public string? TaxOffice { get; set; }
        public string? TradeRegisterNo { get; set; }
        public string? MersisNo { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? Website { get; set; }
        public string? LogoUrl { get; set; }

        public Guid? CountryId { get; set; }
        public Guid? CityId { get; set; }
        public Guid? DistrictId { get; set; }
        public Guid? NeighbourhoodId { get; set; }
        public string? Address { get; set; }
        public string? PostalCode { get; set; }

        public bool IsBlocked { get; set; }

        // Navigation
        public virtual Country? Country { get; set; }
        public virtual City? City { get; set; }
        public virtual District? District { get; set; }
        public virtual Neighbourhood? Neighbourhood { get; set; }
        public virtual ICollection<IntegrationUser> IntegrationUsers { get; set; } = [];
        public virtual ICollection<IntegrationProperty> IntegrationProperties { get; set; } = [];
        public virtual ICollection<IntegrationConnection> IntegrationConnections { get; set; } = [];
        public virtual ICollection<Customer> Customers { get; set; } = [];
        public virtual ICollection<Conversation> Conversations { get; set; } = [];
        public virtual ICollection<ConversationNote> ConversationNotes { get; set; } = [];
        public virtual ICollection<ConversationSegment> ConversationSegments { get; set; } = [];
        public virtual ICollection<ConversationTag> ConversationTags { get; set; } = [];
        public virtual ICollection<ConversationListDescription> ConversationListDescriptions { get; set; } = [];
        public virtual ICollection<UserIntegrationUserSocialMediaAccount> UserIntegrationUserSocialMediaAccounts { get; set; } = [];
        public virtual ICollection<UserSocialMediaAccount> UserSocialMediaAccounts { get; set; } = [];
        public virtual ICollection<Team> Teams { get; set; } = [];
        public virtual ICollection<TeamUser> TeamUsers { get; set; } = [];
        public virtual ICollection<CompanySetting> CompanySettings { get; set; } = [];
        public virtual ICollection<Shortcut> Shortcuts { get; set; } = [];
        public virtual ICollection<AiAssistant> AiAssistants { get; set; } = [];
        public virtual ICollection<QdrantCollection> QdrantCollections { get; set; } = [];
    }
}
