using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class ContactTypeRepository : Repository<ContactType>, IContactTypeRepository
    {
        public ContactTypeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
