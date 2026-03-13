using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes
{
    public class RequestPriorityRepository : Repository<RequestPriority>, IRequestPriorityRepository
    {
        public RequestPriorityRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
