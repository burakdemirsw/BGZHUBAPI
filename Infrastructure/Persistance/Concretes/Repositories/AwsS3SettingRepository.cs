using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class AwsS3SettingRepository : Repository<AwsS3Setting>, IAwsS3SettingRepository
    {
        public AwsS3SettingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
