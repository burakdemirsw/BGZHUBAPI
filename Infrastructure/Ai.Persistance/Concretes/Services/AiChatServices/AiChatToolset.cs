#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.AiAppAnswer;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Services;
using Ai.Persistance.Concretes.Services.AiChatServices.FileEditing;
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
/// <param name="IsAppsSelected">Kullanıcı bu soruda <c>@</c> listesinden BGZHUB'ı seçti (<see cref="AiChatAppsMention"/>).</param>
/// <param name="CanEditFiles">Sohbetteki dosyalar düzenletilebilir (<see cref="AiChatFileEditTool"/>).</param>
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
    bool IsVoice = false,
    bool IsAppsSelected = false,
    bool CanEditFiles = false)
{
    /// <summary>Müşteri kaydına bağlı sohbet yalnız okur.</summary>
    public bool IsReadOnly => SourceInstruction is not null;

    /// <summary>Hafızaya yazılabilir: sohbet yalnız okumaz ve soran bilinir.</summary>
    public bool CanWriteMemory => !IsReadOnly && UserId is not null;

    /// <summary>Uygulamaların işleri (<see cref="IAppActionChatTool"/>) sunulur: sohbet yalnız okumaz ve soran bilinir.</summary>
    public bool CanUseAppActions => !IsReadOnly && UserId is not null;
}

/// <summary>
/// Modele bir istekte sunulan araçlar; kaynak açıldıkça ya da araç yüklendikçe yeniden kurulur. Talimat soru başında bir kez
/// kurulur, sonraki değişiklikler konuşmaya eklenir (<see cref="AiChatToolsetBuilder.BuildChangeAsync"/>).
/// </summary>
/// <param name="Definitions">Modele tanımıyla gönderilen araçlar.</param>
/// <param name="ReadOnlyToolNames">Yalnız okuyan araçlar.</param>
/// <param name="Catalog">Tanımı gönderilmeyen, adı ve kısa açıklamasıyla listelenen araçlar (<c>load_tools</c> ile yüklenir).</param>
/// <param name="LoadedSharedTools">Katalogdaki sohbet araçlarından (rapor, mail) yüklenenler.</param>
/// <param name="Knowledge">Açık kaynakların Bilgi Bankası kayıtları; kaynak açık değilse genel kayıtlar.</param>
/// <param name="HasToolMatch">Koşullu talimatların koşulu (soruya uygun araç var).</param>
/// <param name="HasReportTool">Rapor aracı var (tanımıyla ya da katalogda).</param>
internal sealed record AiChatToolset(
    List<OpenAiTool> Definitions,
    IReadOnlyDictionary<string, OpenAiTool> OfferedTools,
    IReadOnlySet<string> ReadOnlyToolNames,
    IReadOnlyList<AiChatOpenExtension> OpenExtensions,
    IReadOnlyList<AiChatCatalogEntry> Catalog,
    IReadOnlySet<string> LoadedSharedTools,
    AiChatKnowledgeInfo Knowledge,
    bool HasToolMatch,
    bool HasReportTool)
{
    /// <summary>Aracın ait olduğu açık kaynak; sohbetin kendi araçlarında null.</summary>
    public AiChatOpenExtension? FindOwner(string? toolName)
        => OpenExtensions.FirstOrDefault(extension => extension.Tools.Any(tool => tool.Name.Equals(toolName, StringComparison.OrdinalIgnoreCase)));

    public bool IsOpen(AiChatExtensionInfo extension) => OpenExtensions.Any(open => open.Info.ExtensionId == extension.ExtensionId);

    /// <summary>Tanımı verilmemiş araç; tanımı verilmişse ya da hiç yoksa null.</summary>
    public AiChatCatalogEntry? FindInCatalog(string? toolName)
        => Catalog.FirstOrDefault(entry => entry.Name.Equals(toolName, StringComparison.OrdinalIgnoreCase));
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
    private static readonly JsonSerializerOptions DefinitionJsonOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <param name="loadedSharedTools">Katalogdaki sohbet araçlarından (rapor, mail) tanımı verilecek olanlar.</param>
    public async Task<AiChatToolset> BuildAsync(
        AiChatTurnSetup setup,
        IReadOnlyList<AiChatOpenExtension> openExtensions,
        IReadOnlySet<string> loadedSharedTools,
        CancellationToken cancellationToken)
    {
        var erp = openExtensions.FirstOrDefault(extension => extension.IsErp);
        var readOnlyNames = openExtensions
            .SelectMany(GetReadOnlyTools)
            .Select(tool => tool.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var catalog = new List<AiChatCatalogEntry>();

        // Önce sohbetin kendi araçları, en sonda kaynakların araçları: liste soru boyunca yalnız sonundan uzar, sağlayıcının
        // önbelleği kaynak açılınca da geçerli kalır.
        var tools = new List<OpenAiTool>();
        // Rapor aracı açık kaynakların bütün araçlarını (yüklenmemiş olanlar dahil) bilir: tanımı araç yüklendikçe değişmesin
        var reportTool = await reportChatTool.GetToolAsync(
            setup.CompanyId, openExtensions.SelectMany(extension => extension.Tools).ToList(), erp is not null, cancellationToken);
        AddShared(reportTool, isReadOnly: true);
        AddReadOnly(await savedReportChatTool.GetToolAsync(setup.CompanyId, setup.UserId, cancellationToken));
        AddReadOnly(AiChatFileTool.GetTool(setup.Files));
        // Firmanın kaydını değiştirmez, yeni dosya hazırlar: dosyalı soruda da onaysız çalışır
        AddReadOnly(setup.CanEditFiles ? AiChatFileEditTool.GetTool() : null);
        // Tek kaynak soru başında açıldıysa açılacak başka kaynak yoktur
        if (setup.UsableExtensions.Count > 1 || openExtensions.Count == 0)
            AddReadOnly(AiChatDataSourceTool.GetTool(setup.UsableExtensions));

        // Mail gönderen, hafızaya yazan ve sorgu kaydeden araçlar
        if (!setup.IsReadOnly)
        {
            AddShared(reportMailChatTool.GetTool(setup.UserId), isReadOnly: false);
            AddShared(chatMailTool.GetTool(setup.UserId), isReadOnly: false);
            if (setup.CanWriteMemory)
                tools.AddRange(memoryChatTool.GetTools());

            // Uygulamaların (Akıllı Uyarılar, E-Ticaret SMS …) ayarları ve kayıtları, soranın adına ve yetkisiyle
            if (setup.CanUseAppActions)
            {
                foreach (var appActionTool in appActionChatTool.GetReadTools())
                    AddReadOnly(appActionTool);
                tools.Add(appActionChatTool.GetChangeTool());
            }
        }

        var sourceTools = new List<OpenAiTool>();
        foreach (var extension in openExtensions)
        {
            foreach (var tool in GetAllTools(setup, extension))
            {
                if (extension.IsLoaded(tool.Name))
                    sourceTools.Add(tool);
                else
                    catalog.Add(AiChatToolCatalog.ToEntry(tool, extension.Info.ExtensionId));
            }
        }

        // Tanımı soru boyunca aynıdır; kaynağı olan firmada açılan kaynak çok araçlı olabilir
        if (catalog.Count > 0 || setup.UsableExtensions.Count > 0)
            AddReadOnly(AiChatToolCatalog.GetTool());
        tools.AddRange(sourceTools);

        // Araç yükleme ekranda adım olarak gösterilmez, adım metni istenmez
        var definitions = tools
            .DistinctBy(tool => tool.Name, StringComparer.OrdinalIgnoreCase)
            .Select(tool => AiChatToolCatalog.IsLoadTool(tool.Name) ? tool : AiChatStepNote.AddTo(tool))
            .ToList();
        var offered = definitions.ToDictionary(tool => tool.Name, StringComparer.OrdinalIgnoreCase);
        return new AiChatToolset(
            definitions,
            offered,
            readOnlyNames,
            openExtensions,
            catalog.Where(entry => !offered.ContainsKey(entry.Name)).DistinctBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase).ToList(),
            loadedSharedTools,
            openExtensions.Count == 0
                ? await contextService.GetKnowledgeAsync(setup.CompanyId, null, cancellationToken)
                : Merge(openExtensions),
            // Kaynak açılmadan "uygun araç yok" denmez; model gerekeni açar
            openExtensions.Count == 0 || erp?.ToolSelection.HasToolMatch == true,
            reportTool is not null);

        void AddReadOnly(OpenAiTool? tool)
        {
            if (tool is null)
                return;
            tools.Add(tool);
            readOnlyNames.Add(tool.Name);
        }

        // Seyrek kullanılan uzun tanımlı sohbet aracı: yüklenmediyse adıyla listelenir
        void AddShared(OpenAiTool? tool, bool isReadOnly)
        {
            if (tool is null)
                return;
            if (isReadOnly)
                readOnlyNames.Add(tool.Name);
            if (loadedSharedTools.Contains(tool.Name) || !AiChatToolCatalog.DeferredSharedToolNames.Contains(tool.Name))
                tools.Add(tool);
            else
                catalog.Add(AiChatToolCatalog.ToEntry(tool, null));
        }
    }

    /// <summary>Kaynağın tanımı verilmemiş araçları; hepsi yüklüyse boş.</summary>
    public List<AiChatCatalogEntry> GetCatalog(AiChatTurnSetup setup, AiChatOpenExtension extension)
        => GetAllTools(setup, extension)
            .Where(tool => !extension.IsLoaded(tool.Name))
            .Select(tool => AiChatToolCatalog.ToEntry(tool, extension.Info.ExtensionId))
            .ToList();

    /// <summary>Kaynağın modele sunulabilecek bütün araçları: kendi araçları ve ERP'de sorgu kaydetme / okuma araçları.</summary>
    private IReadOnlyList<OpenAiTool> GetAllTools(AiChatTurnSetup setup, AiChatOpenExtension extension)
        => extension.IsErp && !setup.IsReadOnly
            ? [.. extension.Tools, .. customQueryChatTool.GetTools(extension.ToolSelection)]
            : extension.Tools;

    /// <summary>Sorunun sistem talimatı; soru boyunca değişmez. Koşullu talimatlar (ör. uygun araç yoksa) soru başındaki araçlara göre eklenir.</summary>
    public async Task<string> BuildSystemPromptAsync(AiChatTurnSetup setup, AiChatToolset toolset, CancellationToken cancellationToken)
    {
        var openExtensions = toolset.OpenExtensions;
        var erp = openExtensions.FirstOrDefault(extension => extension.IsErp);

        return AiChatInstructionBuilder.BuildSystemPrompt(
            toolset.Knowledge,
            toolset.HasToolMatch,
            [
                AiChatMemoryPrompt.Build(setup.Memories ?? [], setup.CanWriteMemory),
                AiChatDataSourceTool.BuildInstruction(
                    setup.UsableExtensions,
                    openExtensions.Select(extension => extension.Info).ToList(),
                    setup.SelectedExtensions,
                    toolset.HasReportTool,
                    toolset.OfferedTools.ContainsKey(AiReportChatTool.ToolName)),
                setup.IsAppsSelected ? AiChatAppsMention.BuildInstruction(setup.CanUseAppActions) : null,
                AiChatToolCatalog.BuildInstruction(toolset.Catalog, openExtensions),
                // Kaynak listesi soru boyunca aynıdır; ERP'li firmada rapor aracı ERP açılınca gelir
                !setup.IsReadOnly && setup.UserId is not null && setup.UsableExtensions.Count > 0 ? AiReportChatTool.ShortcutInstruction : null,
                .. openExtensions.Select(BuildClosedToolsInstruction),
                AiChatStepNote.Instruction,
                setup.Files.Count > 0 ? AiChatFileTool.Instruction : null,
                setup.CanEditFiles ? AiChatFileEditInstructions.BuildChatInstruction(setup.Files) : null,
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

    /// <summary>
    /// Araç seti değiştiyse konuşmaya eklenecek sistem mesajı: açılan kaynakların talimatları ve Bilgi Bankası kayıtları, eklenen /
    /// tanımı değişen / kaldırılan araçlar. Talimat ve ilk araç listesi değişmediği için istemin önbelleği geçerli kalır.
    /// Değişiklik yoksa null.
    /// </summary>
    /// <param name="openedExtensions">Bu turda açılan kaynaklar.</param>
    public async Task<OpenAiInputItem?> BuildChangeAsync(
        AiChatTurnSetup setup,
        AiChatToolset previous,
        AiChatToolset current,
        IReadOnlyList<AiChatOpenExtension> openedExtensions,
        CancellationToken cancellationToken)
    {
        var added = current.Definitions
            .Where(tool => !previous.OfferedTools.TryGetValue(tool.Name, out var before) || !IsSameDefinition(before, tool))
            .ToList();
        var removed = previous.Definitions
            .Where(tool => !current.OfferedTools.TryGetValue(tool.Name, out var now) || !IsSameDefinition(tool, now))
            .Select(tool => tool.Name)
            .ToList();

        var sections = new List<string?>();
        foreach (var extension in openedExtensions)
        {
            sections.Add($"VERİ KAYNAĞI AÇILDI: {extension.Info.Name}");
            sections.Add(BuildClosedToolsInstruction(extension));
            if (extension.IsErp)
                sections.Add(await BuildSavedQueriesInstructionAsync(setup, extension, cancellationToken));
        }
        sections.Add(AiChatInstructionBuilder.BuildKnowledgeUpdate(previous.Knowledge, previous.HasToolMatch, current.Knowledge, current.HasToolMatch));
        var newNames = added.Where(tool => !previous.OfferedTools.ContainsKey(tool.Name)).Select(tool => tool.Name).ToList();
        if (newNames.Count > 0)
            sections.Add("Yüklenen araçlar (artık kullanılabilir): " + string.Join(", ", newNames));
        var changedNames = added.Where(tool => previous.OfferedTools.ContainsKey(tool.Name)).Select(tool => tool.Name).ToList();
        if (changedNames.Count > 0)
            sections.Add("Tanımı güncellenen araçlar: " + string.Join(", ", changedNames));

        var text = string.Join("\n\n", sections.Where(section => !string.IsNullOrWhiteSpace(section)));
        if (string.IsNullOrWhiteSpace(text) && removed.Count == 0)
            return null;

        return new OpenAiInputItem
        {
            Role = "system",
            Content = string.IsNullOrWhiteSpace(text) ? "Araç listesi güncellendi." : text,
            ToolChange = new AiToolChange(added, removed)
        };
    }

    private static bool IsSameDefinition(OpenAiTool first, OpenAiTool second)
        => ReferenceEquals(first, second)
            || JsonSerializer.Serialize(first, DefinitionJsonOptions) == JsonSerializer.Serialize(second, DefinitionJsonOptions);

    private static IReadOnlyList<OpenAiTool> GetReadOnlyTools(AiChatOpenExtension extension)
        => extension.IsErp ? AiChatReadOnlyTools.Filter(extension.ToolSelection).Tools : AiChatReadOnlyTools.Filter(extension.Tools);

    private static List<AiChatExtensionInfo> GetClosedExtensions(AiChatTurnSetup setup, IReadOnlyList<AiChatOpenExtension> openExtensions)
        => setup.UsableExtensions.Where(extension => openExtensions.All(open => open.Info.ExtensionId != extension.ExtensionId)).ToList();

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
