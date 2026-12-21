using Application.Repositories;
using Extension.Domain.Entities;

namespace Extension.Application.Repositories;

public interface IWhatsAppConversationRepository : IRepository<WhatsAppConversation>
{
}

public interface IWhatsAppMessageRepository : IRepository<WhatsAppMessage>
{
}
