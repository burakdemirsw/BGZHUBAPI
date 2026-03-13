using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class NetGsmSetting : BaseEntity
    {
        public Guid IntegrationId { get; set; }
        public string UserName { get; set; }
        public string Password { get; set; }
        public string MessageHeader { get; set; }
        public bool IsFirst { get; set; }
        public bool IsBlocked { get; set; }

        public virtual Integration Application { get; set; }
    }
}
