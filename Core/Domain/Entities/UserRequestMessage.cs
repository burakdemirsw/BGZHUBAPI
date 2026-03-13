using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    public class UserRequestMessage : BaseEntity
    {
        public Guid RequestId { get; set; }
        public Guid SenderUserId { get; set; }
        public string Message { get; set; }
        public bool IsBlocked { get; set; }

        public virtual UserRequest Request { get; set; }
        public virtual User SenderUser { get; set; }
    }
}
