using Application.Repositories;
using Domain.Entities;
using Persistance.Context;

namespace Persistance.Concretes.Repositories
{
    public class MailSettingRepository : Repository<MailSetting>, IMailSettingRepository
    {
        public MailSettingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
