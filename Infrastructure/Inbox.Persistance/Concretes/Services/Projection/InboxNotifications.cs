using Inbox.Application.DTOs;
using Inbox.Application.Services;
using Inbox.Domain.Constants;

namespace Inbox.Persistance.Concretes.Services.Projection;

internal static class InboxNotifications
{
    public static InboxActivityNotification From(InboxProjectionResult result)
        => new(
            result.ConversationId,
            result.HasNewMessage ? InboxCodes.ActivityKinds.Message : InboxCodes.ActivityKinds.State,
            result.HasNewCustomerMessage,
            result.IsMuted,
            InboxCodes.ConversationTypes.NameOf(result.TypeCode));
}
