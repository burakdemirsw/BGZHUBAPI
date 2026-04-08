using System;
using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class User : BaseEntity
    {
        public string Name { get; set; }
        public string LastName { get; set; }
        public string Email { get; set; }
        public string Password { get; set; }
        public string PasswordHashed { get; set; }
        public DateTime LastLoginDate { get; set; }
        public string RefreshToken { get; set; }
        public DateTime RefreshTokenEndDate { get; set; }
        public string Gender { get; set; }
        public bool IsBlocked { get; set; }
        public bool? IsMailConfirmed { get; set; }
        public string? MailConfirmToken { get; set; }
        public DateTime? MailConfirmTokenExpiry { get; set; }
        public string? PhotoUrl { get; set; }
        public string? PhoneNumber { get; set; }

        public Guid? CompanyId { get; set; }
        public string UserTypeCode { get; set; }

        // Navigation
        public virtual Company? Company { get; set; }
        public virtual UserType UserType { get; set; }
        public virtual ICollection<IntegrationUser> IntegrationUsers { get; set; }
        public virtual ICollection<IntegrationProperty> IntegrationProperties { get; set; }
        public virtual ICollection<RoleUser> RoleUsers { get; set; }
        public virtual ICollection<UserCompany> UserCompanies { get; set; }
        public virtual ICollection<UserInvoice> UserInvoices { get; set; }
        public virtual ICollection<UserRequest> UserRequests { get; set; }
        public virtual ICollection<UserRequest> AssignedUserRequests { get; set; }
        public virtual ICollection<UserRequestMessage> UserRequestMessages { get; set; }
        public virtual ICollection<NotificationUser> NotificationUsers { get; set; }
        public virtual ICollection<TeamUser> TeamUsers { get; set; }
    }
}
