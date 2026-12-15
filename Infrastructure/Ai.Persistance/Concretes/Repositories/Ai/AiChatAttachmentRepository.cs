using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class AiChatAttachmentRepository : Repository<AiChatAttachment>, IAiChatAttachmentRepository
    {
        public AiChatAttachmentRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
