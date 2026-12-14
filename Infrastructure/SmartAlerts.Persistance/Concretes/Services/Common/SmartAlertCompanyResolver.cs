using System;
using System.Threading;
using System.Threading.Tasks;
using SmartAlerts.Application.Repositories;
using SmartAlerts.Domain.Exceptions;

namespace SmartAlerts.Persistance.Concretes.Services.Common;

/// <summary>Panel uçlarında şirket istekte gelmez; oturumdaki kullanıcıdan çözülür.</summary>
internal static class SmartAlertCompanyResolver
{
    public static async Task<Guid> ResolveCompanyIdAsync(
        this ISmartAlertReferenceRepository referenceRepository, Guid userId, CancellationToken cancellationToken)
        => await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
           ?? throw SmartAlertErrors.CompanyNotResolved;
}
