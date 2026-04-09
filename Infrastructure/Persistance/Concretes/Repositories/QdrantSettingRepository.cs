using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class QdrantSettingRepository : Repository<QdrantSetting>, IQdrantSettingRepository
    {
        public QdrantSettingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
