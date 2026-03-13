using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class MailSetting : BaseEntity
    {
        public Guid ApplicationId { get; set; }
        public string UserName { get; set; }
        public string Password { get; set; }
        public string? ApplicationPassword { get; set; }
        public string SmtpAddress { get; set; }
        public int SmtpPort { get; set; }
        public bool IsFirst { get; set; }
        public bool IsBlocked { get; set; }

        public virtual Application Application { get; set; }
    }
}
