using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class ConversationFavoriteRepository : Repository<ConversationFavorite>, IConversationFavoriteRepository
    {
        public ConversationFavoriteRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
