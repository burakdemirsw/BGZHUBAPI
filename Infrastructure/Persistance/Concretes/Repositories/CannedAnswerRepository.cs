using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class CannedAnswerRepository : Repository<CannedAnswer>, ICannedAnswerRepository
    {
        public CannedAnswerRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
