using Ai.Application.Repositories;
using Ai.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Ai.Persistance.Concretes.Repositories
{
    public class AiChatVoiceSettingRepository : Repository<AiChatVoiceSetting>, IAiChatVoiceSettingRepository
    {
        public AiChatVoiceSettingRepository(AIMessageDbContext context) : base(context)
        {
        }
    }
}
