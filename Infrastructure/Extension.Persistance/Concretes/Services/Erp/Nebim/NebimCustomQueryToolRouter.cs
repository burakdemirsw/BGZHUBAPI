using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Extension.Application.DTOs.Nebim;
using Extension.Application.Services.Nebim;
using Extension.Persistance.Concretes.Services.Erp.Nebim.Setup;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim;

/// <summary>
/// Nebim araçlarına AI'ın yazdığı sorguları ekler: <c>run_query</c> sorguyu bir kez, <c>run_custom_query</c> BgzHub'daki
/// kayıttan çalıştırır; diğer araçlar <see cref="NebimToolRouter"/>'a geçer. Sohbet, Excel ve özel raporlar aynı yolu kullanır.
/// İki araç da, sorguyu çalıştıran prosedür (<c>ai_run_query</c>) müşterinin Nebim'inde kurulabildiyse sunulur; açık / kapalı
/// olmaları veritabanındaki bir satıra bağlı değildir.
/// </summary>
public sealed class NebimCustomQueryToolRouter(
    NebimToolRouter toolRouter,
    INebimCustomQueryService customQueryService,
    NebimQueryRunner queryRunner,
    NebimProcedureSetupReader setupReader) : INebimToolRouter
{
    // Bu adların tanımı koddadır; NebimQueries'te eski sürümlerden kalan satırları (silinene dek) modele verilmez.
    private static readonly HashSet<string> ReplacedTools = new(StringComparer.OrdinalIgnoreCase)
    {
        NebimCustomQueryTools.RunOnce, NebimCustomQueryTools.Run, NebimCustomQueryTools.Save, NebimCustomQueryTools.LegacyList
    };

    /// <inheritdoc />
    public async Task<NebimToolSelectionResponse> SelectToolsAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        var selection = await toolRouter.SelectToolsAsync(companyId, cancellationToken);
        var tools = selection.Tools.Where(tool => !ReplacedTools.Contains(tool.Name)).ToList();
        if (await CanRunQueryAsync(companyId, cancellationToken))
            tools.AddRange([NebimCustomQueryToolDefinitions.Run(), NebimCustomQueryToolDefinitions.RunOnce()]);

        return new NebimToolSelectionResponse(tools);
    }

    /// <inheritdoc />
    public async Task<List<OpenAiTool>> GetToolsByNamesAsync(Guid companyId, IEnumerable<string> toolNames, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(toolNames);

        var requestedNames = toolNames.Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return (await SelectToolsAsync(companyId, cancellationToken)).Tools.Where(tool => requestedNames.Contains(tool.Name)).OrderBy(tool => tool.Name).ToList();
    }

    /// <inheritdoc />
    public async Task<NebimToolExecutionResponse> ExecuteToolAsync(Guid companyId, string toolName, string argumentsJson, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolName);

        var isRunOnce = NebimCustomQueryTools.IsRunOnce(toolName);
        if (!isRunOnce && !NebimCustomQueryTools.IsRun(toolName))
            return await toolRouter.ExecuteToolAsync(companyId, toolName, argumentsJson, cancellationToken);

        if (!await CanRunQueryAsync(companyId, cancellationToken))
            throw new InvalidOperationException($"Active Nebim query not found for tool: {toolName}");

        try
        {
            return isRunOnce
                ? await RunOnceAsync(companyId, argumentsJson, cancellationToken)
                : await RunSavedAsync(companyId, argumentsJson, cancellationToken);
        }
        // Aynı alanı iki kez yazan JSON çözümlenir ama okunurken ArgumentException verir.
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            return Failure(toolName, "Argümanlar okunamadı; geçerli bir JSON nesnesi gönder.");
        }
    }

    private async Task<NebimToolExecutionResponse> RunOnceAsync(Guid companyId, string argumentsJson, CancellationToken cancellationToken)
    {
        var arguments = NebimCustomQueryReader.ReadFirstRow(argumentsJson);
        if (NebimCustomQueryReader.ReadText(arguments, "SqlText") is not { } sqlText)
            return Failure(NebimCustomQueryTools.RunOnce, "SqlText zorunludur: çalıştırılacak SELECT sorgusu.");

        var query = new NebimQueryRunner.Query(
            sqlText,
            NebimCustomQueryReader.ReadText(arguments, "Parameters"),
            NebimCustomQueryReader.ReadText(arguments, "OrderBy"),
            NebimCustomQueryReader.ReadText(arguments, "Page"),
            NebimCustomQueryReader.ReadText(arguments, "PageSize"));
        return await queryRunner.RunAsync(companyId, NebimCustomQueryTools.RunOnce, query, cancellationToken);
    }

    private async Task<NebimToolExecutionResponse> RunSavedAsync(Guid companyId, string argumentsJson, CancellationToken cancellationToken)
    {
        var name = NebimCustomQueryReader.ReadQueryName(argumentsJson);
        if (await customQueryService.FindTextAsync(companyId, name, cancellationToken) is not { } saved)
            return Failure(NebimCustomQueryTools.Run, $"Kayıtlı özel sorgu bulunamadı: {name}");

        var arguments = NebimCustomQueryReader.ReadFirstRow(argumentsJson);
        var (parameters, error) = NebimQueryParameters.Bind(saved.Parameters, NebimCustomQueryReader.ReadText(arguments, "Parameters"));
        if (error is not null)
            return Failure(NebimCustomQueryTools.Run, error);

        var query = new NebimQueryRunner.Query(
            saved.SqlText,
            parameters,
            saved.OrderBy,
            NebimCustomQueryReader.ReadText(arguments, "Page"),
            NebimCustomQueryReader.ReadText(arguments, "PageSize"));
        return await queryRunner.RunAsync(companyId, NebimCustomQueryTools.Run, query, cancellationToken);
    }

    /// <summary>Sorguyu çalıştıran prosedür müşterinin Nebim'inde kurulabildi (kurulamadığı bilinmiyor).</summary>
    private async Task<bool> CanRunQueryAsync(Guid companyId, CancellationToken cancellationToken)
        => !(await setupReader.GetUnavailableNamesAsync(companyId, cancellationToken)).Contains(NebimQueryRunner.ProcedureName);

    private static NebimToolExecutionResponse Failure(string toolName, string message)
        => new(false, toolName, toolName, string.Empty, "{}", null, null, message);
}
