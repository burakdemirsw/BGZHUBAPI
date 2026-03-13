using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes
{
    public class MenuRepository : Repository<Menu>, IMenuRepository
    {
        public MenuRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
