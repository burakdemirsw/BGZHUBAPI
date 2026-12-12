using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class ReleaseNoteRepository : Repository<ReleaseNote>, IReleaseNoteRepository
    {
        public ReleaseNoteRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
