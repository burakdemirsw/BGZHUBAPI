using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SmartAlerts.Application.DTOs;

namespace SmartAlerts.Application.Repositories;

/// <summary>Ana sistemin salt okunur tabloları: kullanıcı ve eklentiler.</summary>
public interface ISmartAlertReferenceRepository
{
    Task<Guid?> GetUserCompanyIdAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Şirketin açık eklentilerinden izlenebilenler (<paramref name="providerCodes"/>).</summary>
    Task<List<SmartAlertChannel>> GetChannelsAsync(Guid companyId, IReadOnlyCollection<string> providerCodes, CancellationToken cancellationToken = default);
}
