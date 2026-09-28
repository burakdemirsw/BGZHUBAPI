using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories
{
    public class CargoLogRepository : Repository<CargoLog>, ICargoLogRepository
    {
        public CargoLogRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
