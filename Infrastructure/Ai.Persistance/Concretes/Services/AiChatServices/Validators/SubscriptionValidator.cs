using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Application.Repositories;
using Ai.Application.Repositories;
using Ai.Application.Services;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Validators;
/// <summary>
/// Firmanın aktif aboneliği ve mesaj limiti kontrolü.
/// 1) Aktif abonelik var mı?
/// 2) Plan'daki MaxMessageCount aşıldı mı? (AiRequestLog'dan CompanyId ile sayılır)
/// </summary>
public sealed class SubscriptionValidator : IAiChatValidator
{
    private readonly ISubscriptionRepository _subscriptionRepository;
    private readonly IAiRequestLogRepository _aiRequestLogRepository;
    private readonly ILogger<SubscriptionValidator> _logger;

    public int Order => 0;

    public SubscriptionValidator(
        ISubscriptionRepository subscriptionRepository,
        IAiRequestLogRepository aiRequestLogRepository,
        ILogger<SubscriptionValidator> logger)
    {
        _subscriptionRepository = subscriptionRepository;
        _aiRequestLogRepository = aiRequestLogRepository;
        _logger = logger;
    }

    public async Task<AiChatValidationResult?> ValidateAsync(AiChatRequest request)
    {
        var now = DateTime.UtcNow;

        // 1. Aktif abonelik kontrolü
        var subscription = await _subscriptionRepository
            .GetWhere(s => s.CompanyId == request.CompanyId
                        && s.IsActive
                        && !s.IsCancelled
                        && s.StartDate <= now
                        && s.EndDate >= now, tracking: false)
            .Include(s => s.Plan)
            .OrderByDescending(s => s.EndDate)
            .FirstOrDefaultAsync();

        if (subscription is null)
        {
            _logger.LogWarning(
                "Aktif abonelik bulunamadı, AI yanıt üretilmeyecek: CompanyId={CompanyId}",
                request.CompanyId);

            return new AiChatValidationResult(
                true,
                "NO_SUBSCRIPTION",
                $"CompanyId={request.CompanyId} için aktif abonelik bulunamadı.",
                "Aktif abonelik bulunamadı.",
                new AiChatResponse(
                    false,
                    "Aktif bir aboneliğiniz bulunmamaktadır. Lütfen bir plan satın alın.",
                    null,
                    null, null, null, null, null));
        }

        // 2. MaxMessageCount kontrolü
        var maxMessages = subscription.Plan?.MaxMessageCount ?? 0;
        if (maxMessages <= 0)
            return null;

        var messageCount = await _aiRequestLogRepository
            .GetWhere(log => log.CompanyId == request.CompanyId
                          && log.IsSuccess
                          && log.CreatedDate >= subscription.StartDate
                          && log.CreatedDate <= subscription.EndDate, tracking: false)
            .CountAsync();

        if (messageCount >= maxMessages)
        {
            _logger.LogWarning(
                "Mesaj limiti aşıldı, AI yanıt üretilmeyecek: CompanyId={CompanyId}, Kullanılan={Used}, Limit={Limit}",
                request.CompanyId, messageCount, maxMessages);

            return new AiChatValidationResult(
                true,
                "MESSAGE_LIMIT_EXCEEDED",
                $"CompanyId={request.CompanyId} mesaj limitini aştı. Kullanılan={messageCount}, Limit={maxMessages}, Abonelik={subscription.Id}.",
                $"Mesaj limiti aşıldı ({messageCount}/{maxMessages}).",
                new AiChatResponse(
                    false,
                    $"Aylık mesaj limitinize ulaştınız ({messageCount}/{maxMessages}). Lütfen planınızı yükseltin.",
                    null,
                    null, null, null, null, null));
        }

        return null;
    }
}
