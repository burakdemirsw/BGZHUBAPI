using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class MessageRepository : Repository<Message>, IMessageRepository
    {
        public MessageRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
