using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Persistance.Concretes.Repositories;
using Persistance.Context;

namespace Extension.Persistance.Concretes.Repositories;

public class InstagramConversationRepository(AIMessageDbContext context)
    : Repository<InstagramConversation>(context), IInstagramConversationRepository
{
}

public class InstagramMessageRepository(AIMessageDbContext context)
    : Repository<InstagramMessage>(context), IInstagramMessageRepository
{
}

public class InstagramAppSettingRepository(AIMessageDbContext context)
    : Repository<InstagramAppSetting>(context), IInstagramAppSettingRepository
{
}
