using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SmartAlerts.Application.DTOs;

namespace SmartAlerts.Application.Repositories;

/// <summary>Ana sistemin salt okunur tabloları: kullanıcı, eklentiler ve iade talepleri.</summary>
public interface ISmartAlertReferenceRepository
{
    Task<Guid?> GetUserCompanyIdAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Şirketin açık eklentilerinden siparişi okunabilenler (<paramref name="providerCodes"/>).</summary>
    Task<List<SmartAlertChannel>> GetChannelsAsync(Guid companyId, IReadOnlyCollection<string> providerCodes, CancellationToken cancellationToken = default);

    /// <summary>Şirketin Sipariş Takip &amp; İade'de hiç iade talebi var mı.</summary>
    Task<bool> HasReturnClaimsAsync(Guid companyId, CancellationToken cancellationToken = default);

    /// <summary>Verilen andan sonraki, reddedilmemiş ve iptal edilmemiş iade taleplerinin barkodlu ürünleri.</summary>
    Task<List<SmartAlertReturnLine>> GetReturnLinesAsync(Guid companyId, DateTime since, CancellationToken cancellationToken = default);
}
