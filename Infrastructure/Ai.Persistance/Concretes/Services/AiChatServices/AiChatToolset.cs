#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.AiAppAnswer;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Services;
using Ai.Persistance.Concretes.Services.AiChatServices.Files;
using Ai.Persistance.Concretes.Services.AiChatServices.Mail;
using Ai.Persistance.Concretes.Services.Reports;
using Extension.Application.Services;
using Extension.Application.Services.Nebim;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>Sorunun araç setini ve talimatını belirleyen, soru boyunca değişmeyen bilgiler.</summary>
/// <param name="UsableExtensions">Şirketin sohbette işe yarayan bütün kaynakları.</param>
/// <param name="SelectedExtensions">Kullanıcının bu soruda @ ile seçtikleri.</param>
/// <param name="SourceInstruction">Müşteri kaydına bağlı sohbetin talimatı; diğer sohbetlerde null.</param>
/// <param name="WebSearch">Bu soruda internette arama sınırları; aranmıyorsa null.</param>
/// <param name="Memories">Firmanın ve soranın hafızası (soru başında bir kez okunur).</param>
/// <param name="IsVoice">Soru sesli sohbetten geldi; cevap sesli okunacak.</param>
internal sealed record AiChatTurnSetup(
    Guid CompanyId,
    Guid? UserId,
    IReadOnlyList<AiChatExtensionInfo> UsableExtensions,
    IReadOnlyList<AiChatExtensionInfo> SelectedExtensions,
    IReadOnlyList<AiChatConversationFile> Files,
    string? SourceInstruction,
    AiAnswerRules Rules,
    AiWebSearchLimits? WebSearch,
    IReadOnlyList<AiMemoryPromptEntry>? Memories = null,
    bool IsVoice = false)
{
    /// <summary>Müşteri kaydına bağlı sohbet yalnız okur.</summary>
    public bool IsReadOnly => SourceInstruction is not null;

    /// <summary>Hafızaya yazılabilir: sohbet yalnız okumaz ve soran bilinir.</summary>
    public bool CanWriteMemory => !IsReadOnly && UserId is not null;
}

/// <summary>Modele bir istekte sunulan araçlar ve sistem talimatı; kaynak açıldıkça yeniden kurulur.</summary>
/// <param name="Definitions">Modele gönderilen araç tanımları.</param>
/// <param name="ReadOnlyToolNames">Yalnız okuyan araçlar.</param>
internal sealed record AiChatToolset(
    string SystemPrompt,
    List<OpenAiTool> Definitions,
    IReadOnlyDictionary<string, OpenAiTool> OfferedTools,
    IReadOnlySet<string> ReadOnlyToolNames,
    IReadOnlyList<AiChatOpenExtension> OpenExtensions)
{
    /// <summary>Aracın ait olduğu açık kaynak; sohbetin kendi araçlarında null.</summary>
    public AiChatOpenExtension? FindOwner(string? toolName)
        => OpenExtensions.FirstOrDefault(extension => extension.Tools.Any(tool => tool.Name.Equals(toolName, StringComparison.OrdinalIgnoreCase)));

    public bool IsOpen(AiChatExtensionInfo extension) => OpenExtensions.Any(open => open.Info.ExtensionId == extension.ExtensionId);
}

/// <summary>Açık kaynaklara göre modele sunulacak araçları ve talimatı kurar.</summary>
internal sealed class AiChatToolsetBuilder(
    IAiChatContextService contextService,
    INebimCustomQueryService customQueryService,
    IAiReportChatTool reportChatTool,
    IAiSavedReportChatTool savedReportChatTool,
    IAiReportMailChatTool reportMailChatTool,
    IAiChatMailChatTool chatMailTool,
    IAiMemoryChatTool memoryChatTool,
    INebimCustomQueryChatTool customQueryChatTool,
    IAppActionChatTool appActionChatTool)
{
    public async Task<AiChatToolset> BuildAsync(
        AiChatTurnSetup setup, IReadOnlyList<AiChatOpenExtension> openExtensions, CancellationToken cancellationToken)
    {
        var erp = openExtensions.FirstOrDefault(extension => extension.IsErp);
        var tools = openExtensions.SelectMany(extension => extension.Tools).ToList();
        var readOnlyNames = openExtensions
            .SelectMany(GetReadOnlyTools)
            .Select(tool => tool.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var reportTool = await reportChatTool.GetToolAsync(setup.CompanyId, tools, erp is not null, cancellationToken);
        AddReadOnly(reportTool);
        AddReadOnly(await savedReportChatTool.GetToolAsync(setup.CompanyId, setup.UserId, cancellationToken));
        AddReadOnly(AiChatFileTool.GetTool(setup.Files));
        if (openExtensions.Count < AiChatDataSourceTool.MaxOpenSources)
            AddReadOnly(AiChatDataSourceTool.GetTool(GetClosedExtensions(setup, openExtensions)));

        // Mail gönderen, hafızaya yazan ve sorgu kaydeden araçlar
        if (!setup.IsReadOnly)
        {
            if (reportMailChatTool.GetTool(setup.UserId) is { } reportMailTool)
                tools.Add(reportMailTool);
            if (chatMailTool.GetTool(setup.UserId) is { } mailTool)
                tools.Add(mailTool);
            if (setup.CanWriteMemory)
                tools.AddRange(memoryChatTool.GetTools());
            if (erp is not null)
                tools.AddRange(customQueryChatTool.GetTools(erp.ToolSelection));

            // Uygulamaların (Akıllı Uyarılar, E-Ticaret SMS …) ayarları ve kayıtları, soranın adına ve yetkisiyle
            if (setup.UserId is not null)
            {
                foreach (var appActionTool in appActionChatTool.GetReadTools())
                    AddReadOnly(appActionTool);
                tools.Add(appActionChatTool.GetChangeTool());
            }
        }

        var definitions = tools
            .DistinctBy(tool => tool.Name, StringComparer.OrdinalIgnoreCase)
            .Select(AiChatStepNote.AddTo)
            .ToList();
        return new AiChatToolset(
            await BuildSystemPromptAsync(setup, openExtensions, erp, reportTool is not null, cancellationToken),
            definitions,
            definitions.ToDictionary(tool => tool.Name, StringComparer.OrdinalIgnoreCase),
            readOnlyNames,
            openExtensions);

        void AddReadOnly(OpenAiTool? tool)
        {
            if (tool is null)
                return;
            tools.Add(tool);
            readOnlyNames.Add(tool.Name);
        }
    }

    private static IReadOnlyList<OpenAiTool> GetReadOnlyTools(AiChatOpenExtension extension)
        => extension.IsErp ? AiChatReadOnlyTools.Filter(extension.ToolSelection).Tools : AiChatReadOnlyTools.Filter(extension.Tools);

    private static List<AiChatExtensionInfo> GetClosedExtensions(AiChatTurnSetup setup, IReadOnlyList<AiChatOpenExtension> openExtensions)
        => setup.UsableExtensions.Where(extension => openExtensions.All(open => open.Info.ExtensionId != extension.ExtensionId)).ToList();

    /// <summary>Koşullu talimatlar (ör. uygun araç yoksa) araçlara göre eklendiği için talimat araçlarla birlikte kurulur.</summary>
    private async Task<string> BuildSystemPromptAsync(
        AiChatTurnSetup setup, IReadOnlyList<AiChatOpenExtension> openExtensions, AiChatOpenExtension? erp, bool hasReportTool, CancellationToken cancellationToken)
    {
        var knowledge = openExtensions.Count == 0
            ? await contextService.GetKnowledgeAsync(setup.CompanyId, null, cancellationToken)
            : Merge(openExtensions);
        // Kaynak açılmadan "uygun araç yok" denmez; model gerekeni açar
        var hasToolMatch = openExtensions.Count == 0 || erp?.ToolSelection.HasToolMatch == true;

        return AiChatInstructionBuilder.BuildSystemPrompt(
            knowledge,
            hasToolMatch,
            [
                AiChatMemoryPrompt.Build(setup.Memories ?? [], setup.CanWriteMemory),
                AiChatDataSourceTool.BuildInstruction(
                    setup.UsableExtensions, openExtensions.Select(extension => extension.Info).ToList(), setup.SelectedExtensions, hasReportTool),
                .. openExtensions.Select(BuildClosedToolsInstruction),
                AiChatStepNote.Instruction,
                setup.Files.Count > 0 ? AiChatFileTool.Instruction : null,
                // Müşteri sohbetinin paneli dardır ve cevap çoğunlukla müşteriye yazılacak metindir
                setup.IsReadOnly ? null : AiChatFollowUps.Instruction,
                setup.IsReadOnly ? null : AiChatInstructionBuilder.FormatInstruction,
                setup.WebSearch is null ? null : AiChatInstructionBuilder.BuildWebSearchInstruction(setup.WebSearch),
                !setup.IsReadOnly && setup.Rules.Effort.IsDeepResearch ? AiChatInstructionBuilder.BuildDeepResearchInstruction(setup.WebSearch is not null) : null,
                !setup.IsReadOnly && setup.IsVoice ? AiChatInstructionBuilder.VoiceInstruction : null,
                AiChatChartBuilder.Instruction,
                AiChatInstructionBuilder.ExcelInstruction,
                erp is null ? null : await BuildSavedQueriesInstructionAsync(setup, erp, cancellationToken),
                setup.SourceInstruction
            ]);
    }

    /// <summary>Kapalı işlemler; birden çok kaynak açıkken hangi kaynağın olduğu da yazılır.</summary>
    private static string? BuildClosedToolsInstruction(AiChatOpenExtension extension)
        => AiChatInstructionBuilder.BuildClosedToolsInstruction(extension.CodeTools, extension.ToolAccess) is { } instruction
            ? $"{extension.Info.Name} - {instruction}"
            : null;

    /// <summary>
    /// Kullanıcıların kaydettirdiği özel sorgular: model aynı tür soruda tablo inceleyip sorguyu baştan yazmasın. Özel sorgu
    /// çalıştırılamıyorsa (araç kapalı) <c>null</c>.
    /// </summary>
    private async Task<string?> BuildSavedQueriesInstructionAsync(AiChatTurnSetup setup, AiChatOpenExtension erp, CancellationToken cancellationToken)
    {
        if (!erp.ToolSelection.CandidateToolNames.Exists(NebimCustomQueryTools.IsRun))
            return null;

        // Sorgu kaydedilemeyen sohbette kayıtlı sorgunun güncellenmesi de önerilmez
        return AiChatInstructionBuilder.BuildSavedQueriesInstruction(
            await customQueryService.GetCatalogAsync(setup.CompanyId, cancellationToken),
            !setup.IsReadOnly && erp.ToolSelection.CandidateToolNames.Exists(NebimCustomQueryTools.IsRunOnce));
    }

    /// <summary>Kaynakların bilgileri; eklentiye bağlı olmayan kayıtlar her kaynakta bulunduğu için tekrarları atılır.</summary>
    private static AiChatKnowledgeInfo Merge(IReadOnlyList<AiChatOpenExtension> openExtensions)
    {
        return openExtensions.Count == 1
            ? openExtensions[0].Knowledge
            : new AiChatKnowledgeInfo(
                MergeEntries(knowledge => knowledge.Policies),
                MergeEntries(knowledge => knowledge.Instructions),
                MergeEntries(knowledge => knowledge.Knowledge));

        List<KnowledgeBasePromptEntry> MergeEntries(Func<AiChatKnowledgeInfo, IReadOnlyList<KnowledgeBasePromptEntry>> select)
            => openExtensions.SelectMany(extension => select(extension.Knowledge)).Distinct().ToList();
    }
}
