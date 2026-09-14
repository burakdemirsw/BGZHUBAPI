using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories;

public class NebimMissingToolRequestRepository : Repository<NebimMissingToolRequest>, INebimMissingToolRequestRepository
{
    public NebimMissingToolRequestRepository(AIMessageDbContext context) : base(context)
    {
    }
}