using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class CompanyClaudeWorkspaceRepository : Repository<CompanyClaudeWorkspace>, ICompanyClaudeWorkspaceRepository
    {
        public CompanyClaudeWorkspaceRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
