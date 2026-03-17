using System;
using System.Collections.Generic;

namespace Application.DTOs.ConversationFavorite
{
    public record ConversationFavoriteResponse(
        Guid Id,
        Guid UserId,
        Guid ConversationId,
        DateTime CreatedDate
    );

    public record AddFavoriteRequest(
        Guid UserId,
        Guid ConversationId
    );

    public record AddFavoritesRequest(
        Guid UserId,
        List<Guid> ConversationIds
    );
}
