using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ai.Application.Services;

namespace Ai.Persistance.Concretes.Services.AiChatServices.Validators;
/// <summary>
/// AI Chat validasyon servisi - Kayıtlı tüm validatörleri sırasıyla çalıştırır.
/// </summary>
public sealed class AiChatValidationService : IAiChatValidationService
{
    private readonly IEnumerable<IAiChatValidator> _validators;

    public AiChatValidationService(IEnumerable<IAiChatValidator> validators)
    {
        _validators = validators;
    }

    public async Task<AiChatValidationResult?> ValidateAsync(AiChatRequest request)
    {
        foreach (var validator in _validators.OrderBy(v => v.Order))
        {
            var result = await validator.ValidateAsync(request);
            if (result is not null)
                return result;
        }

        return null;
    }
}
