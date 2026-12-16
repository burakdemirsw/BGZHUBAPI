using System;
using System.Threading;
using System.Threading.Tasks;
using Application.Services;
using Extension.Application.Repositories;
using Extension.Application.Services.Instagram;
using Extension.Application.Services.Marketplace;
using Extension.Domain.Entities;
using Extension.Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Extension.Persistance.Concretes.Services.Instagram;

/// <summary>
/// Sohbetler'den Instagram'a cevap. Instagram cevaba kişinin son mesajından sonra 24 saat izin verir; süre geçince cevap
/// alanı kapanır. Giden mesaj Instagram'dan bildirimle de geri gelir; aynı mesaj kimliği ikinci kez yazılmaz.
/// </summary>
public sealed class InstagramMessageService(
    IInstagramConversationRepository conversationRepository,
    IInstagramMessageRepository messageRepository,
    IMarketplaceCredentialProvider credentialProvider,
    ICompanyAccessService companyAccessService,
    InstagramGraphClient graphClient) : IInstagramMessageService
{
    /// <inheritdoc />
    public async Task<InstagramReplyState> GetReplyStateAsync(Guid userId, Guid conversationId, CancellationToken cancellationToken = default)
    {
        var conversation = await FindAsync(userId, conversationId, tracking: false, cancellationToken);
        var windowEnd = WindowEnd(conversation);
        return windowEnd > DateTime.UtcNow
            ? new InstagramReplyState(true, null, conversation.CustomerUsername, windowEnd)
            : new InstagramReplyState(false, InstagramErrors.ReplyWindowClosed.Message, conversation.CustomerUsername, windowEnd);
    }

    /// <inheritdoc />
    public async Task SendAsync(Guid userId, Guid conversationId, string text, CancellationToken cancellationToken = default)
    {
        var conversation = await FindAsync(userId, conversationId, tracking: true, cancellationToken);
        if (!(WindowEnd(conversation) > DateTime.UtcNow))
            throw InstagramErrors.ReplyWindowClosed;

        var credentials = await credentialProvider.GetCredentialsAsync(conversation.CompanyId, InstagramCodes.ProviderCode, cancellationToken);
        var accessToken = credentials.Get(InstagramCodes.SettingKeys.AccessToken) ?? throw InstagramErrors.AccessTokenMissing;
        var messageId = await graphClient.SendTextAsync(accessToken, conversation.AccountExternalId, conversation.CustomerExternalId, text, cancellationToken);

        var now = DateTime.UtcNow;
        // Instagram'ın bildirimi gönderme yanıtından önce gelmiş olabilir: o kayıt panelden yazılan cevap olarak işaretlenir.
        var echoed = await messageRepository
            .GetWhere(m => m.ConversationId == conversation.Id && m.ExternalMessageId == messageId)
            .FirstOrDefaultAsync(cancellationToken);
        if (echoed is null)
        {
            await messageRepository.AddAsync(new InstagramMessage
            {
                Id = Guid.NewGuid(),
                ConversationId = conversation.Id,
                ExternalMessageId = messageId,
                RoleCode = InstagramCodes.MessageRoles.Agent,
                Text = text,
                SenderUserId = userId,
                SentDate = now,
                CreatedDate = now,
                UpdatedDate = now,
            });
        }
        else
        {
            echoed.RoleCode = InstagramCodes.MessageRoles.Agent;
            echoed.SenderUserId = userId;
            echoed.UpdatedDate = now;
        }

        if (conversation.LastMessageDate is null || now > conversation.LastMessageDate)
            conversation.LastMessageDate = now;
        conversation.UpdatedDate = now;
        await conversationRepository.SaveChangesAsync();
    }

    private static DateTime? WindowEnd(InstagramConversation conversation)
        => conversation.LastCustomerMessageDate?.AddHours(InstagramCodes.ReplyWindowHours);

    private async Task<InstagramConversation> FindAsync(Guid userId, Guid conversationId, bool tracking, CancellationToken cancellationToken)
    {
        var conversation = await conversationRepository
            .GetWhere(c => c.Id == conversationId, tracking)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw InstagramErrors.ConversationNotFound;
        await companyAccessService.EnsureCanAccessCompanyAsync(userId, conversation.CompanyId, cancellationToken);
        return conversation;
    }
}
