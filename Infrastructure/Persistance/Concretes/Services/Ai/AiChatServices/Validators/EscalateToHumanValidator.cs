using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Application.Repositories;
using Application.Services;

namespace Persistance.Concretes.Services.Ai.AiChatServices.Validators;

/// <summary>
/// Konuşma insana devredilmişse AI yanıt üretmesini engeller.
/// </summary>
public sealed class EscalateToHumanValidator : IAiChatValidator
{
    private readonly IConversationRepository _conversationRepository;
    private readonly ILogger<EscalateToHumanValidator> _logger;

    public int Order => 1;

    public EscalateToHumanValidator(
        IConversationRepository conversationRepository,
        ILogger<EscalateToHumanValidator> logger)
    {
        _conversationRepository = conversationRepository;
        _logger = logger;
    }

    public async Task<AiChatValidationResult?> ValidateAsync(AiChatRequest request)
    {
        var conversation = await _conversationRepository
            .GetWhere(c => c.Id == request.ConversationId, tracking: false)
            .FirstOrDefaultAsync();

        if (conversation is null)
        {
            return new AiChatValidationResult(
                true,
                "Konuşma bulunamadı.",
                new AiChatResponse(false, null, "Konuşma bulunamadı.", null, null, null, null, null));
        }

        if (conversation.IsEscalateToHuman)
        {
            _logger.LogInformation(
                "Konuşma insana devredilmiş, AI yanıt üretilmeyecek: ConversationId={ConversationId}",
                request.ConversationId);

            return new AiChatValidationResult(
                true,
                "Konuşma bir satış temsilcisine aktarılmıştır.",
                new AiChatResponse(
                    false,
                    "Konuşma bir başka satış temsilcimize aktarılmıştır, lütfen bekleyiniz.",
                    null,
                    null, null, null, null, null));
        }

        return null;
    }
}
