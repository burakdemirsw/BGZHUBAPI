using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Domain.Exceptions;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.Nebim;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim.Setup;

/// <summary>
/// Paketteki prosedürleri müşterinin Nebim veritabanına kurar: kurulu olanların özetini okur, eksik ve eski olanları kurucu
/// prosedürle basar. Biri kurulamazsa diğerleri devam eder. Sonucu kaydetmez (<see cref="NebimProcedureSetupService"/>).
/// </summary>
public sealed class NebimProcedureInstaller(
    INebimProcedureInstallerClient client,
    NebimProcedurePackage package,
    ILogger<NebimProcedureInstaller> logger)
{
    /// <summary>STRING_AGG SQL Server 2017 ile geldi.</summary>
    private const int MinMajorVersion = 14;

    private const int ReasonMaxLength = 300;

    private const string CreatePermissionMessage = "Nebim bağlantısındaki kullanıcının prosedür oluşturma yetkisi yok.";

    /// <summary>Nebim'in kurulumdan önceki hâli.</summary>
    /// <param name="Hashes">Kurulu ai_ nesneleri; özeti olmayan (elle basılmış) nesnede değer <c>null</c>.</param>
    private sealed record DatabaseState(Dictionary<string, string?> Hashes, HashSet<string> Tables, int MajorVersion, bool CanCreate);

    /// <param name="onlyName">Doluysa yalnız bu nesne ve kullandığı ortak fonksiyonlar kurulur.</param>
    public async Task<NebimProcedureSetupResult> InstallAsync(Guid companyId, string? onlyName = null, CancellationToken cancellationToken = default)
    {
        var targets = package.Scripts
            .Where(script => onlyName is null || script.IsFunction || script.Name.Equals(onlyName, StringComparison.OrdinalIgnoreCase))
            .ToList();

        string sessionId;
        DatabaseState state;
        try
        {
            sessionId = await client.OpenSessionAsync(companyId, cancellationToken);
            try
            {
                state = await ReadStateAsync(companyId, sessionId, cancellationToken);
            }
            catch (AppException ex) when (NebimErrorReader.IsMissingProcedure(ex.Message, NebimProcedurePackage.InstallerName))
            {
                var creation = await client.TryCreateInstallerAsync(companyId, package.InstallerScript, cancellationToken);
                if (creation == NebimInstallerCreation.NotSupported)
                    return Blocked(NebimProcedureSetupStatuses.InstallerMissing, targets.Count, "Nebim'de kurulum adımı henüz çalıştırılmadı.");
                if (creation == NebimInstallerCreation.PermissionDenied)
                    return Blocked(NebimProcedureSetupStatuses.PermissionDenied, targets.Count, CreatePermissionMessage);

                state = await ReadStateAsync(companyId, sessionId, cancellationToken);
            }
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Nebim prosedürleri kontrol edilemedi. CompanyId={CompanyId}", companyId);
            return Blocked(NebimProcedureSetupStatuses.Failed, targets.Count, $"Nebim'e bağlanılamadı: {NebimErrorReader.Describe(ex.Message, ReasonMaxLength)}");
        }

        if (state.MajorVersion < MinMajorVersion)
            return Blocked(NebimProcedureSetupStatuses.VersionUnsupported, targets.Count, "Nebim'in veritabanı sunucusu SQL Server 2017 ya da daha yeni olmalı.");

        return await InstallTargetsAsync(companyId, sessionId, state, targets, cancellationToken);
    }

    private async Task<NebimProcedureSetupResult> InstallTargetsAsync(
        Guid companyId, string sessionId, DatabaseState state, List<NebimProcedureScript> targets, CancellationToken cancellationToken)
    {
        var issues = new List<NebimProcedureIssue>();
        var installedCount = 0;
        string? connectionError = null;

        foreach (var script in targets)
        {
            var missingTables = script.RequiredTables.Where(table => !state.Tables.Contains(table)).ToList();
            if (missingTables.Count > 0)
            {
                issues.Add(new NebimProcedureIssue(script.Name, $"Nebim veritabanında {string.Join(", ", missingTables)} yok.", IsUsable: false, IsNotApplicable: true));
                continue;
            }

            var rendered = script.Render(state.Tables);
            var isExisting = state.Hashes.TryGetValue(script.Name, out var installedHash);
            if (isExisting && rendered.Hash.Equals(installedHash, StringComparison.OrdinalIgnoreCase))
            {
                installedCount++;
                continue;
            }

            var error = connectionError ?? (state.CanCreate ? null : CreatePermissionMessage);
            if (error is null)
            {
                try
                {
                    await client.RunInstallerAsync(
                        companyId,
                        sessionId,
                        [new("Name", script.Name), new("Script", rendered.Text), new("Hash", rendered.Hash), new("Tables", string.Empty)],
                        cancellationToken);
                    installedCount++;
                    continue;
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    logger.LogWarning(ex, "Nebim prosedürü kurulamadı. CompanyId={CompanyId}, Procedure={Procedure}", companyId, script.Name);
                    error = NebimErrorReader.Describe(ex.Message, ReasonMaxLength);

                    // Bağlantı koptuysa kalanlar tek tek zaman aşımına bırakılmaz
                    if (ex is HttpRequestException or OperationCanceledException or AppException { ErrorCode: AppErrors.NebimSqlConnectionFailedCode })
                        connectionError = error;
                }
            }

            issues.Add(new NebimProcedureIssue(script.Name, error, IsUsable: isExisting, IsNotApplicable: false));
        }

        var totalCount = targets.Count - issues.Count(issue => issue.IsNotApplicable);
        var (status, message) = installedCount == totalCount
            ? (NebimProcedureSetupStatuses.Completed, (string?)null)
            : connectionError is not null ? (NebimProcedureSetupStatuses.Failed, "Nebim bağlantısı kurulum sırasında kesildi.")
            : !state.CanCreate ? (NebimProcedureSetupStatuses.PermissionDenied, CreatePermissionMessage)
            : (NebimProcedureSetupStatuses.Partial, "Bazı prosedürler kurulamadı.");

        return new NebimProcedureSetupResult(status, totalCount, installedCount, message, issues);
    }

    private async Task<DatabaseState> ReadStateAsync(Guid companyId, string sessionId, CancellationToken cancellationToken)
    {
        var json = await client.RunInstallerAsync(
            companyId,
            sessionId,
            [new("Name", string.Empty), new("Script", string.Empty), new("Hash", string.Empty), new("Tables", string.Join(',', package.Tables))],
            cancellationToken);

        // Kurucunun kendisi de listededir: en az bir satır gelir
        var rows = (JsonNode.Parse(json) as JsonArray)?.OfType<JsonObject>().ToList();
        if (rows is not { Count: > 0 })
            throw new JsonException("Nebim kurulum durumu okunamadı.");

        var hashes = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        var tables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            if (NebimCustomQueryReader.ReadText(row, "ItemName") is not { } name)
                continue;

            if (NebimCustomQueryReader.ReadText(row, "ItemType") == "table")
                tables.Add(name);
            else
                hashes[name] = NebimCustomQueryReader.ReadText(row, "ScriptHash");
        }

        return new DatabaseState(hashes, tables, ReadNumber(rows[0], "MajorVersion"), ReadNumber(rows[0], "CanCreate") == 1);
    }

    private static int ReadNumber(JsonObject row, string name)
        => int.TryParse(NebimCustomQueryReader.ReadText(row, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;

    private static NebimProcedureSetupResult Blocked(string status, int totalCount, string message) => new(status, totalCount, 0, message, []);
}
