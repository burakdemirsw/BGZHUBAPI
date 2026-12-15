#nullable enable

using Ai.Application.DTOs.Chat;
using Ai.Domain.Entities;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Files;

internal static class AiChatAttachmentMapper
{
    internal static AiChatAttachmentResponse ToResponse(AiChatAttachment attachment)
        => new(attachment.Id, attachment.FileName, attachment.Kind, attachment.FileSize, attachment.Url, attachment.PageCount);
}
