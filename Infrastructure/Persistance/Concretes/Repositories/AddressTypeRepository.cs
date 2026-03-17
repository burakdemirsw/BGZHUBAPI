using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class AddressTypeRepository : Repository<AddressType>, IAddressTypeRepository
    {
        public AddressTypeRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
