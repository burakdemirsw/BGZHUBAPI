using System;
using System.Threading;
using System.Threading.Tasks;
using OrderSms.Application.Repositories;
using OrderSms.Domain.Exceptions;

namespace OrderSms.Persistance.Concretes.Services.Common;

/// <summary>Panel uçlarında şirket istekte gelmez; oturumdaki kullanıcıdan çözülür.</summary>
internal static class OrderSmsCompanyResolver
{
    public static async Task<Guid> ResolveCompanyIdAsync(
        this IOrderSmsReferenceRepository referenceRepository,
        Guid userId,
        CancellationToken cancellationToken)
        => await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
           ?? throw OrderSmsErrors.CompanyNotResolved;
}
