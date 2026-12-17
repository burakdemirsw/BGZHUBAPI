using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.ConnectionTest;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.Nebim;
using Extension.Persistance.Concretes.Services.Erp.Nebim.Setup;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim.Connection;

/// <summary>Şirketin bağlantı ayarını okur ve çağrıyı seçili yola (Integrator / SQL Server) devreder.</summary>
public sealed class NebimClient(
    IMarketplaceCredentialProvider credentialProvider,
    IEnumerable<INebimConnectionChannel> channels) : INebimClient, INebimProcedureInstallerClient
{
    /// <inheritdoc />
    public Task ConnectAsync(Guid companyId, CancellationToken cancellationToken = default) => OpenSessionAsync(companyId, cancellationToken);

    /// <inheritdoc />
    public async Task<string> PostAsync(Guid companyId, string content, string operationName, CancellationToken cancellationToken = default)
    {
        var (channel, credentials) = await ResolveAsync(companyId, cancellationToken);
        return await channel.PostAsync(companyId, credentials, content, operationName, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<string> RunProcAsync(Guid companyId, NebimRunProcRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.ProcName))
            throw AppErrors.NebimProcNameRequired;
        // Kurucu nesne oluşturabilir: AI aracından ve genel uçtan çağrılamaz
        if (NebimReservedProcedures.IsReserved(request.ProcName))
            throw AppErrors.NebimProcNameReserved;

        var (channel, credentials) = await ResolveAsync(companyId, cancellationToken);
        return await channel.RunProcAsync(companyId, credentials, request, sessionId: null, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<string> OpenSessionAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var (channel, credentials) = await ResolveAsync(companyId, cancellationToken);
        return await channel.OpenSessionAsync(companyId, credentials, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<NebimInstallerCreation> TryCreateInstallerAsync(Guid companyId, string installerScript, CancellationToken cancellationToken = default)
    {
        var (channel, credentials) = await ResolveAsync(companyId, cancellationToken);
        return await channel.TryCreateInstallerAsync(companyId, credentials, installerScript, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<string> RunInstallerAsync(Guid companyId, string sessionId, IReadOnlyList<NebimProcParameter> parameters, CancellationToken cancellationToken = default)
    {
        var (channel, credentials) = await ResolveAsync(companyId, cancellationToken);
        return await channel.RunProcAsync(
            companyId, credentials, new NebimRunProcRequest(NebimProcedurePackage.InstallerName, parameters), sessionId, cancellationToken);
    }

    private async Task<(INebimConnectionChannel Channel, MarketplaceCredentials Credentials)> ResolveAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var credentials = await credentialProvider.GetCredentialsAsync(companyId, ExtensionConnectionTestCodes.Nebim, cancellationToken);
        var method = NebimConnectionMethods.Resolve(credentials);
        return (channels.First(channel => channel.Method == method), credentials);
    }
}
