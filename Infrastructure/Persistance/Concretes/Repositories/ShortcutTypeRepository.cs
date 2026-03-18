using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class ShortcutTypeRepository : Repository<ShortcutType>, IShortcutTypeRepository
    {
        public ShortcutTypeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
