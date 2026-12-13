#nullable enable

using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>Sistem Yöneticisi'nin müşterilere toplu gönderdiği mail (dbo.MailCampaigns). Tarihler UTC'dir.</summary>
    public class MailCampaign : BaseEntity, IMailContent
    {
        public string Name { get; set; } = string.Empty;

        /// <summary>MailCategories</summary>
        public string Category { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Heading { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
        public string? ButtonText { get; set; }
        public string? ButtonUrl { get; set; }

        /// <summary>MailAudiences: hangi şirketler.</summary>
        public string AudienceCode { get; set; } = string.Empty;
        public Guid? PlanId { get; set; }

        /// <summary>Seçilen şirketlerin Id'leri, virgülle (yalnız MailAudiences.Selected).</summary>
        public string? CompanyIds { get; set; }

        /// <summary>Açıksa şirketin bütün kullanıcılarına, kapalıysa yalnız şirketi açan yetkiliye gider.</summary>
        public bool IsAllUsers { get; set; }

        /// <summary>MailCampaignStatuses</summary>
        public string Status { get; set; } = string.Empty;
        public DateTime? ScheduledDate { get; set; }
        public DateTime? StartedDate { get; set; }
        public DateTime? CompletedDate { get; set; }
        public Guid CreatedUserId { get; set; }
    }
}
