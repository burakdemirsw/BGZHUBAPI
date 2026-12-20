#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.Services;
using Ai.Persistance.Concretes.Services.AiChatServices.FileEditing;
using Ai.Persistance.Concretes.Services.AiChatServices.Files;
using Ai.Persistance.Concretes.Services.AiChatServices.Mail;
using Ai.Persistance.Concretes.Services.Reports;
using Domain.Enums;
using Extension.Application.DTOs.Company;
using Extension.Application.Services;
using Extension.Application.Services.Marketplace;
using Extension.Application.Services.Nebim;
using Microsoft.Extensions.Logging;

namespace Ai.Persistance.Concretes.Services.AiChatServices;

/// <summary>Sohbette açılmış veri kaynağı: eklentinin bu soruda kullanılabilecek araçları ve bilgileri.</summary>
/// <param name="ToolSelection">ERP'nin araç seçimi; ERP olmayan kaynakta boş.</param>
/// <param name="CodeTools">Eklentinin koddaki bütün araçları, izin verilmeyenler dahil.</param>
/// <param name="ToolAccess">Şirketin araç izinleri; aracı olmayan eklentide null.</param>
/// <param name="Tools">Kaynağın bu soruda kullanılabilecek bütün araçları.</param>
/// <param name="LoadedToolNames">
/// Modele tanımıyla sunulan araçlar; null ise hepsi. Çok araçlı kaynakta yalnız gerekenler yüklenir, diğerleri modele adı ve kısa
/// açıklamasıyla listelenir, model istediğini <c>load_tools</c> ile yükler (her araç tanımı her istekte yeniden okunur).
/// </param>
internal sealed record AiChatOpenExtension(
    AiChatExtensionInfo Info,
    bool IsErp,
    NebimToolSelectionResponse ToolSelection,
    IReadOnlyList<OpenAiTool> CodeTools,
    ExtensionToolAccess? ToolAccess,
    IReadOnlyList<OpenAiTool> Tools,
    AiChatKnowledgeInfo Knowledge,
    IReadOnlySet<string>? LoadedToolNames = null)
{
    public bool IsLoaded(string toolName) => LoadedToolNames is null || LoadedToolNames.Contains(toolName);

    /// <summary>Verilen araçlar da yüklenmiş hâli; hepsi zaten yüklüyse kendisi.</summary>
    public AiChatOpenExtension WithLoaded(IEnumerable<string> toolNames)
    {
        if (LoadedToolNames is null)
            return this;

        var loaded = new HashSet<string>(LoadedToolNames, StringComparer.OrdinalIgnoreCase);
        loaded.UnionWith(toolNames);
        return loaded.Count == LoadedToolNames.Count ? this : this with { LoadedToolNames = loaded };
    }
}

/// <param name="Error">Kaynak açılamadıysa kullanıcıya da söylenebilecek neden.</param>
internal sealed record AiChatExtensionLoadResult(AiChatOpenExtension? Extension, string? Error = null);

/// <summary>Şirketin eklentisini sohbette kullanılacak hâliyle açar.</summary>
internal sealed class AiChatExtensionLoader(
    IAiChatContextService contextService,
    INebimToolRouter nebimToolRouter,
    IMarketplaceToolRouter marketplaceToolRouter,
    IExtensionToolPermissionService toolPermissionService,
    ILogger<AiChatExtensionLoader> logger)
{
    internal const string ErpExtensionCode = "nebim";
    private const string ErpUnreachableError = "ERP'ye bağlanılamıyor. Lütfen ERP entegrasyon ayarlarını kontrol edin.";

    private const int MaxInitialSources = 3;

    /// <summary>Bundan çok aracı olan kaynakta araçlar hepsi birden değil, model istedikçe yüklenir.</summary>
    internal const int MaxToolsLoadedAtOnce = 8;

    /// <summary>
    /// ERP açılınca tanımıyla gelen araçlar: hazır aracı olmayan soruda model tabloya bakıp kendi sorgusunu yazar, en çok yüklenen
    /// bunlardı. Yükleme bir tur sürüyor ve araç listesini değiştiriyordu; OpenAI'da liste değişince istemin önbelleği
    /// kullanılamıyor (2026-12-18: tek soruda iki yükleme turu, üç istekte önbellek sıfır).
    /// </summary>
    private static readonly string[] ErpInitialToolNames = [NebimCustomQueryTools.DescribeTables, NebimCustomQueryTools.RunOnce, NebimCustomQueryTools.Run];

    /// <summary>
    /// Bir kaynağa ait olmayan sohbet araçları. Burada olmayan ad ERP'nin sayılır: eksik kalan ad, yalnız onu kullanan
    /// sohbette ERP'yi açtırır.
    /// </summary>
    private static readonly HashSet<string> SharedToolNames = new(StringComparer.OrdinalIgnoreCase)
    {
        AiReportChatTool.ToolName, AiSavedReportChatTool.ToolName, AiReportMailChatTool.ToolName, AiChatMailChatTool.ToolName,
        AiMemoryChatTool.SaveToolName, AiMemoryChatTool.ForgetToolName, AiChatFileTool.ToolName, AiChatFileEditTool.ToolName, AiChatToolCatalog.ToolName,
        AppActionChatTool.ListToolName, AppActionChatTool.DescribeToolName, AppActionChatTool.ReadToolName, AppActionChatTool.ChangeToolName
    };

    /// <summary>Geçmişte çağrılan araçların adları: devam sorusunda aynı araçlar baştan yüklenir.</summary>
    internal static List<string> GetCalledToolNames(IReadOnlyList<ChatHistoryItem> history)
        => history
            .Where(item => item.ItemType == ChatHistoryItemType.FunctionCall && !string.IsNullOrWhiteSpace(item.ToolName))
            .Select(item => item.ToolName!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static readonly NebimToolSelectionResponse EmptyToolSelection = new([]);

    internal static bool IsErp(AiChatExtensionInfo extension)
        => string.Equals(extension.Code, ErpExtensionCode, StringComparison.OrdinalIgnoreCase);

    /// <summary>Sohbette işe yarayan eklentiler: ERP ve koddaki aracı olanlar.</summary>
    public IReadOnlyList<AiChatExtensionInfo> FilterUsable(IReadOnlyList<AiChatExtensionInfo> extensions)
        => extensions.Where(extension => IsErp(extension) || GetCodeTools(extension).Count > 0).ToList();

    /// <summary>Aracın eklentisi; koddaki hiçbir eklentide yoksa null (ERP'nin araç adları serbesttir).</summary>
    private AiChatExtensionInfo? FindByCodeTool(IReadOnlyList<AiChatExtensionInfo> extensions, string toolName)
        => extensions.FirstOrDefault(extension => !IsErp(extension)
            && GetCodeTools(extension).Any(tool => tool.Name.Equals(toolName, StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    /// Soru başlarken açılacak kaynaklar: seçilenler; seçilmediyse tek kaynak, yoksa önceki sorunun kullandıkları ("peki dün?"
    /// gibi devam sorusunda kaynak yeniden açılmasın), yoksa geçmişte "@" ile anılan. Hiçbiri yoksa boştur: sohbetin daha
    /// eski sorularında kullanılan kaynağa <see cref="FindUsedExtensions"/> ile bakılır, o da yoksa gerekeni model açar.
    /// </summary>
    public IReadOnlyList<AiChatExtensionInfo> PickInitial(
        IReadOnlyList<AiChatExtensionInfo> usable, IReadOnlyList<AiChatExtensionInfo> selected, IReadOnlyList<ChatHistoryItem> history)
    {
        if (selected.Count > 0)
            return selected.Take(AiChatDataSourceTool.MaxOpenSources).ToList();
        if (usable.Count == 1)
            return usable;

        var previous = FindUsedExtensions(usable, history);
        return previous.Count > 0 ? previous : FindLastMentioned(usable, history);
    }

    /// <summary>Araç çağrılarının kaynakları, en son kullanılan başta.</summary>
    /// <param name="items">Eskiden yeniye geçmiş; araç çağrısı olmayan öğeler atlanır.</param>
    public IReadOnlyList<AiChatExtensionInfo> FindUsedExtensions(IReadOnlyList<AiChatExtensionInfo> usable, IReadOnlyList<ChatHistoryItem> items)
        => items
            .Where(item => item.ItemType == ChatHistoryItemType.FunctionCall)
            .Select(item => FindUsedExtension(usable, item))
            .OfType<AiChatExtensionInfo>()
            .Reverse()
            .DistinctBy(extension => extension.ExtensionId)
            .Take(MaxInitialSources)
            .ToList();

    /// <summary>
    /// Bu istekte sunulmayan aracın kapalı kaynağı: model önceki sorularda kullandığı aracı kaynağı açmadan çağırdı. Aracın
    /// sahibi bilinmiyorsa (uydurulmuş ad, sohbet aracı) ya da kaynağı zaten açıksa null.
    /// </summary>
    public async Task<AiChatExtensionInfo?> FindClosedOwnerAsync(
        Guid companyId,
        IReadOnlyList<AiChatExtensionInfo> usable,
        IReadOnlyList<AiChatOpenExtension> openExtensions,
        string toolName,
        CancellationToken cancellationToken)
    {
        if (SharedToolNames.Contains(toolName) || AiChatDataSourceTool.IsOpenTool(toolName))
            return null;

        var owner = FindByCodeTool(usable, toolName);
        // ERP'nin araçları pazaryeri araçlarıyla birlikte durmaz: ad, ERP'nin bu şirketteki araçlarında aranır
        if (owner is null
            && usable.FirstOrDefault(IsErp) is { } erp
            && openExtensions.All(open => open.Info.ExtensionId != erp.ExtensionId)
            && await IsErpToolAsync(companyId, toolName, cancellationToken))
            owner = erp;

        return owner is not null && openExtensions.All(open => open.Info.ExtensionId != owner.ExtensionId) ? owner : null;
    }

    private async Task<bool> IsErpToolAsync(Guid companyId, string toolName, CancellationToken cancellationToken)
    {
        try
        {
            return (await nebimToolRouter.SelectToolsAsync(companyId, cancellationToken)).Tools
                .Any(tool => tool.Name.Equals(toolName, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Okunamazsa araç sunulmamış sayılır, model hatayı görür
            logger.LogError(ex, "ERP araçları okunamadı. CompanyId={CompanyId}, Tool={ToolName}", companyId, toolName);
            return false;
        }
    }

    private AiChatExtensionInfo? FindUsedExtension(IReadOnlyList<AiChatExtensionInfo> usable, ChatHistoryItem toolCall)
    {
        if (toolCall.ToolName is not { } toolName || SharedToolNames.Contains(toolName))
            return null;
        if (AiChatDataSourceTool.IsOpenTool(toolName))
            return AiChatDataSourceTool.Find(usable, AiChatDataSourceTool.ReadSource(toolCall.ToolArgs));

        return FindByCodeTool(usable, toolName) ?? usable.FirstOrDefault(IsErp);
    }

    private static List<AiChatExtensionInfo> FindLastMentioned(IReadOnlyList<AiChatExtensionInfo> usable, IReadOnlyList<ChatHistoryItem> history)
        => history
            .Where(item => item.ItemType == ChatHistoryItemType.Message
                && string.Equals(item.Source, nameof(AiMessageSource.user), StringComparison.OrdinalIgnoreCase))
            .Reverse()
            .Select(item => AiChatExtensionResolver.FindMentioned(item.MessageText, usable))
            .FirstOrDefault(mentioned => mentioned.Count > 0)?
            .Take(MaxInitialSources)
            .ToList() ?? [];

    /// <param name="isReadOnly">Yalnız okuyan araçlar açılır (müşteri kaydına bağlı sohbet).</param>
    /// <param name="toolNamesToLoad">
    /// Kaynağın çok aracı varsa yalnız bunlar yüklenir (önceki soruda kullanılanlar ya da modelin istedikleri); az araçlı kaynağın
    /// hepsi yüklenir.
    /// </param>
    public async Task<AiChatExtensionLoadResult> LoadAsync(
        Guid companyId, AiChatExtensionInfo extension, bool isReadOnly, IEnumerable<string> toolNamesToLoad, CancellationToken cancellationToken)
    {
        if (IsErp(extension) && !await contextService.CanAccessNebimAsync(companyId, cancellationToken))
        {
            logger.LogWarning("ERP eklentisi için erişim kontrolü başarısız oldu. CompanyId={CompanyId}", companyId);
            return new AiChatExtensionLoadResult(null, ErpUnreachableError);
        }

        var knowledge = await contextService.GetKnowledgeAsync(companyId, extension.ExtensionId, cancellationToken);
        var opened = IsErp(extension)
            ? await LoadErpAsync(companyId, extension, knowledge, isReadOnly, cancellationToken)
            : await LoadCodeToolsAsync(companyId, extension, knowledge, isReadOnly, cancellationToken);
        if (opened.Tools.Count <= MaxToolsLoadedAtOnce)
            return new AiChatExtensionLoadResult(opened);

        // Kaynakta olmayan ad (sorgu yazma kapalı) bir şey yüklemez
        var loaded = new HashSet<string>(toolNamesToLoad, StringComparer.OrdinalIgnoreCase);
        if (opened.IsErp)
            loaded.UnionWith(ErpInitialToolNames);
        return new AiChatExtensionLoadResult(opened with { LoadedToolNames = loaded });
    }

    /// <summary>ERP'nin şirketteki araçlarından kapalı olmayanlar sunulur (Araç İzinleri).</summary>
    private async Task<AiChatOpenExtension> LoadErpAsync(
        Guid companyId, AiChatExtensionInfo extension, AiChatKnowledgeInfo knowledge, bool isReadOnly, CancellationToken cancellationToken)
    {
        var selection = await nebimToolRouter.SelectToolsAsync(companyId, cancellationToken);
        if (isReadOnly)
            selection = AiChatReadOnlyTools.Filter(selection);

        var access = await toolPermissionService.GetToolAccessAsync(companyId, extension.ExtensionId, cancellationToken);
        var openSelection = new NebimToolSelectionResponse(selection.Tools.Where(tool => !access.IsClosed(tool.Name)).ToList());

        return new AiChatOpenExtension(
            extension, IsErp: true, openSelection, selection.Tools, access, openSelection.Tools, knowledge);
    }

    /// <summary>Koddaki araçlardan yalnız genel olarak açık ve şirketin izin verdiği araçlar sunulur (Araç İzinleri).</summary>
    private async Task<AiChatOpenExtension> LoadCodeToolsAsync(
        Guid companyId, AiChatExtensionInfo extension, AiChatKnowledgeInfo knowledge, bool isReadOnly, CancellationToken cancellationToken)
    {
        var codeTools = GetCodeTools(extension);
        if (codeTools.Count == 0)
            logger.LogWarning("Extension için marketplace tool bulunamadı. ExtensionCode={ExtensionCode}", extension.Code);
        if (isReadOnly)
            codeTools = AiChatReadOnlyTools.Filter(codeTools);

        var access = codeTools.Count == 0
            ? null
            : await toolPermissionService.GetToolAccessAsync(companyId, extension.ExtensionId, cancellationToken);
        var tools = access is null ? codeTools : codeTools.Where(tool => access.AllowedToolNames.Contains(tool.Name)).ToList();
        return new AiChatOpenExtension(extension, IsErp: false, EmptyToolSelection, codeTools, access, tools, knowledge);
    }

    private IReadOnlyList<OpenAiTool> GetCodeTools(AiChatExtensionInfo extension) => MarketplaceExtensionTools.Resolve(marketplaceToolRouter, extension);
}
