using Application.Repositories;
using Extension.Domain.Entities;

namespace Extension.Application.Repositories;

public interface IInstagramConversationRepository : IRepository<InstagramConversation>
{
}

public interface IInstagramMessageRepository : IRepository<InstagramMessage>
{
}

public interface IInstagramAppSettingRepository : IRepository<InstagramAppSetting>
{
}
