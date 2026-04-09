using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class CloudinarySettingRepository : Repository<CloudinarySetting>, ICloudinarySettingRepository
    {
        public CloudinarySettingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
