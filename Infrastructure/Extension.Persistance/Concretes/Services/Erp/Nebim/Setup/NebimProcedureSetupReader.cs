using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Repositories;
using Extension.Domain.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim.Setup;

/// <summary>
/// Kayıtlı kurulum sonuçlarını okur. Tablo henüz açılmadıysa (script API'den sonra çalıştırılırsa) kayıt yok sayılır: sohbet
/// ve ekran çalışmaya devam eder.
/// </summary>
public sealed class NebimProcedureSetupReader(INebimProcedureSetupRepository repository, ILogger<NebimProcedureSetupReader> logger)
{
    /// <summary>SQL Server: nesne bulunamadı.</summary>
    private const int MissingObjectError = 208;

    public Task<NebimProcedureSetup?> FindAsync(Guid companyId, CancellationToken cancellationToken = default)
        => ReadAsync(() => repository.GetWhere(setup => setup.CompanyId == companyId, tracking: false).FirstOrDefaultAsync(cancellationToken), null);

    public Task<List<NebimProcedureSetup>> GetAllAsync(CancellationToken cancellationToken = default)
        => ReadAsync(() => repository.GetAll(tracking: false).ToListAsync(cancellationToken), []);

    /// <summary>Müşterinin Nebim'inde olmadığı bilinen prosedürler; bunları kullanan araç AI'a sunulmaz.</summary>
    public async Task<IReadOnlySet<string>> GetUnavailableNamesAsync(Guid companyId, CancellationToken cancellationToken = default)
        => ReadIssues(await FindAsync(companyId, cancellationToken))
            .Where(issue => !issue.IsUsable)
            .Select(issue => issue.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    internal static List<NebimProcedureIssue> ReadIssues(NebimProcedureSetup? setup)
        => string.IsNullOrWhiteSpace(setup?.IssuesJson) ? [] : JsonSerializer.Deserialize<List<NebimProcedureIssue>>(setup.IssuesJson) ?? [];

    private async Task<T> ReadAsync<T>(Func<Task<T>> read, T fallback)
    {
        try
        {
            return await read();
        }
        catch (SqlException ex) when (ex.Number == MissingObjectError)
        {
            logger.LogWarning("Nebim kurulum tablosu yok: Migrations/Extension/2026-12-13/AddNebimProcedureSetups.sql çalıştırılmalı.");
            return fallback;
        }
    }
}
