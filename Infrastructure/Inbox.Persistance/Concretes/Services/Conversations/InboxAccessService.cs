using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.RoleUser;
using Application.Services;
using Inbox.Application.Repositories;
using Inbox.Application.Services;
using Inbox.Domain.Exceptions;

namespace Inbox.Persistance.Concretes.Services.Conversations;

/// <summary>Oturumdaki kullanıcının şirketi ve görebildiği kanal adaptörleri.</summary>
public sealed record InboxAccess(Guid UserId, Guid CompanyId, IReadOnlyList<IInboxChannelAdapter> Adapters)
{
    public List<string> SourceCodes { get; } = Adapters.Select(a => a.SourceCode).ToList();

    public IInboxChannelAdapter AdapterOf(string sourceCode) => Adapters.First(a => a.SourceCode == sourceCode);
}

/// <summary>
/// Kullanıcı bir kanalın konuşmalarını, o kanalın kendi ekranını görebiliyorsa görür: aboneliği uygulamayı kapsamalı ve
/// rolünde ekranın menüsü olmalıdır. Mesaj Merkezi menüsü tek başına kanal açmaz.
/// </summary>
public sealed class InboxAccessService(
    IInboxReferenceRepository referenceRepository,
    ISubscriptionOverviewService subscriptionService,
    IRoleMenuService roleMenuService,
    IRoleUserService roleUserService,
    IEnumerable<IInboxChannelAdapter> adapters)
{
    public async Task<InboxAccess> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var companyId = await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken) ?? throw InboxErrors.CompanyNotResolved;

        var allowed = new List<IInboxChannelAdapter>();
        foreach (var adapter in adapters)
        {
            if (await roleMenuService.IsUserAuthorizedMenuAsync(userId, adapter.MenuUrl)
                && await subscriptionService.CanUseAppAsync(userId, adapter.AppCode, cancellationToken))
                allowed.Add(adapter);
        }
        return new InboxAccess(userId, companyId, allowed);
    }

    /// <summary>Konuşmayı gizleyen, gizlenenleri gören ve geri getiren: Şirket Yöneticisi ve Sistem Yöneticisi.</summary>
    public async Task<bool> CanManageHiddenAsync(Guid userId, CancellationToken cancellationToken)
        => await roleUserService.IsInRoleAsync(userId, RoleNames.CompanyAdmin, cancellationToken)
            || await roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken);
}
