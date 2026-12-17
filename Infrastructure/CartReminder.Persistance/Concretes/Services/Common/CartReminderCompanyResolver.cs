using System;
using System.Threading;
using System.Threading.Tasks;
using CartReminder.Application.Repositories;
using CartReminder.Domain.Exceptions;

namespace CartReminder.Persistance.Concretes.Services.Common;

/// <summary>Panel uçlarında şirket istekte gelmez; oturumdaki kullanıcıdan çözülür.</summary>
internal static class CartReminderCompanyResolver
{
    public static async Task<Guid> ResolveCompanyIdAsync(
        this ICartReminderReferenceRepository referenceRepository,
        Guid userId,
        CancellationToken cancellationToken)
        => await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
           ?? throw CartReminderErrors.CompanyNotResolved;
}
