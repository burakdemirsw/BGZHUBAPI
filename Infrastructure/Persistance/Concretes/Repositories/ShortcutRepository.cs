using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class ShortcutRepository : Repository<Shortcut>, IShortcutRepository
    {
        public ShortcutRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
