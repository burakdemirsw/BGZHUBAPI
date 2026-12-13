using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.Repositories;
using Domain.Exceptions;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Repositories;
using Extension.Application.Services.ConnectionTest;
using Extension.Application.Services.Nebim;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim.Setup;

/// <inheritdoc cref="INebimProcedureSetupService" />
public sealed class NebimProcedureSetupService(
    INebimProcedureSetupRepository setupRepository,
    ICompanyExtensionRepository companyExtensionRepository,
    IUserRepository userRepository,
    NebimProcedureSetupReader setupReader,
    NebimProcedureInstaller installer,
    NebimProcedurePackage package,
    NebimProcedureSetupQueue queue) : INebimProcedureSetupService
{
    // Aynı sürümde yeniden denenir: engel API güncellenmeden ortadan kalkmış olabilir
    private static readonly HashSet<string> RetriedStatuses = new(StringComparer.Ordinal)
    {
        NebimProcedureSetupStatuses.Failed, NebimProcedureSetupStatuses.InstallerMissing
    };

    /// <inheritdoc />
    public async Task<NebimProcedureSetupResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default)
        => await BuildResponseAsync(await GetCompanyIdAsync(userId, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public async Task<NebimProcedureSetupResponse> StartAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        queue.Enqueue(companyId);
        return await BuildResponseAsync(companyId, cancellationToken);
    }

    /// <inheritdoc />
    public NebimProcedureScriptResponse GetScript(bool isFull)
        => isFull
            ? new NebimProcedureScriptResponse("bgzhub-nebim-kurulum-tam.sql", package.BuildFullScript())
            : new NebimProcedureScriptResponse("bgzhub-nebim-kurulum.sql", package.InstallerScript);

    /// <inheritdoc />
    public async Task RunAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var result = await installer.InstallAsync(companyId, cancellationToken: cancellationToken);
        await SaveAsync(companyId, result, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<List<Guid>> GetOutdatedCompanyIdsAsync(CancellationToken cancellationToken = default)
    {
        var companyIds = await companyExtensionRepository
            .GetWhere(x => x.IsEnabled && x.Extension.IsActive && x.Extension.Code.ToLower() == ExtensionConnectionTestCodes.Nebim
                && (x.IsConnectionTestPassed == true || (x.IsConnectionTestPassed == null && x.IsLegacyConnection)), tracking: false)
            .Select(x => x.CompanyId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var currentIds = (await setupReader.GetAllAsync(cancellationToken))
            .Where(setup => setup.PackageVersion == package.Version && !RetriedStatuses.Contains(setup.Status))
            .Select(setup => setup.CompanyId)
            .ToHashSet();

        return companyIds.Where(companyId => !currentIds.Contains(companyId)).ToList();
    }

    private async Task<NebimProcedureSetupResponse> BuildResponseAsync(Guid companyId, CancellationToken cancellationToken)
    {
        // Sıra durumu kayıttan önce okunur: kurulum arada biterse ekran eski sonucu bitmiş sanmaz, bir kez daha sorar
        var isRunning = queue.IsRunning(companyId);
        var setup = await setupReader.FindAsync(companyId, cancellationToken);

        return setup is null
            ? new NebimProcedureSetupResponse(NebimProcedureSetupStatuses.NotChecked, isRunning, false, package.Scripts.Count, 0, null, [], null)
            : new NebimProcedureSetupResponse(
                setup.Status,
                isRunning,
                setup.PackageVersion != package.Version,
                setup.TotalCount,
                setup.InstalledCount,
                setup.Message,
                NebimProcedureSetupReader.ReadIssues(setup),
                setup.CheckedDate);
    }

    private async Task SaveAsync(Guid companyId, NebimProcedureSetupResult result, CancellationToken cancellationToken)
    {
        var now = DateTime.Now;
        var setup = await setupRepository.GetWhere(x => x.CompanyId == companyId).FirstOrDefaultAsync(cancellationToken);
        var isNew = setup is null;
        setup ??= new NebimProcedureSetup { Id = Guid.NewGuid(), CompanyId = companyId, CreatedDate = now };

        // Bağlanılamayan denemede önceden bilinen eksikler kaybolmaz
        var isChecked = result.Issues.Count > 0 || result.Status == NebimProcedureSetupStatuses.Completed;
        if (isNew || isChecked)
        {
            setup.IssuesJson = result.Issues.Count > 0 ? JsonSerializer.Serialize(result.Issues) : null;
            setup.TotalCount = result.TotalCount;
            setup.InstalledCount = result.InstalledCount;
        }

        setup.Status = result.Status;
        setup.PackageVersion = package.Version;
        setup.Message = result.Message;
        setup.CheckedDate = now;
        setup.UpdatedDate = now;

        if (isNew)
            await setupRepository.AddAsync(setup);
        await setupRepository.SaveChangesAsync();
    }

    private async Task<Guid> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var companyId = await userRepository
            .GetWhere(user => user.Id == userId, tracking: false)
            .Select(user => user.CompanyId)
            .FirstOrDefaultAsync(cancellationToken);

        return companyId is { } id && id != Guid.Empty ? id : throw AppErrors.CompanyAccessDenied;
    }
}
