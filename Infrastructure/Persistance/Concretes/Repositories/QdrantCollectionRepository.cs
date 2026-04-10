using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class QdrantCollectionRepository : Repository<QdrantCollection>, IQdrantCollectionRepository
    {
        public QdrantCollectionRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
