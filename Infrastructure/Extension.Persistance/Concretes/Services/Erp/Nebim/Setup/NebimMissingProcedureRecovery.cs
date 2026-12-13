using System;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Nebim;
using Microsoft.Extensions.Caching.Memory;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim.Setup;

/// <summary>
/// Sohbette "prosedür bulunamadı" hatası alınınca o prosedürü kurar; soru yeniden denenebilir. Başarısız deneme kısa süre
/// tekrarlanmaz ki her soru kurulumu beklemesin. Eksiklerin tamamı arka planda kurulur.
/// </summary>
public sealed class NebimMissingProcedureRecovery(
    NebimProcedureInstaller installer,
    NebimProcedurePackage package,
    NebimProcedureSetupQueue queue,
    IMemoryCache cache)
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(10);

    /// <returns>Prosedür kuruldu, çağrı yeniden denenebilir.</returns>
    public async Task<bool> TryInstallAsync(Guid companyId, string procedureName, string error, CancellationToken cancellationToken = default)
    {
        if (!queue.IsAutomatic || !package.Contains(procedureName) || !NebimErrorReader.IsMissingProcedure(error, procedureName))
            return false;

        var cacheKey = $"nebim:setup-retry:{companyId}:{procedureName}";
        if (cache.TryGetValue(cacheKey, out _))
            return false;
        cache.Set(cacheKey, true, RetryDelay);

        var result = await installer.InstallAsync(companyId, procedureName, cancellationToken);
        queue.EnqueueAutomatic(companyId);

        return result.Status is NebimProcedureSetupStatuses.Completed or NebimProcedureSetupStatuses.Partial
            && !ContainsIssue(result, procedureName);
    }

    private static bool ContainsIssue(NebimProcedureSetupResult result, string procedureName)
    {
        foreach (var issue in result.Issues)
        {
            if (issue.Name.Equals(procedureName, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
