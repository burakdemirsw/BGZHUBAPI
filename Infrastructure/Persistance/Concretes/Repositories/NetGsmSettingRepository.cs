using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class NetGsmSettingRepository : Repository<NetGsmSetting>, INetGsmSettingRepository
    {
        public NetGsmSettingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
