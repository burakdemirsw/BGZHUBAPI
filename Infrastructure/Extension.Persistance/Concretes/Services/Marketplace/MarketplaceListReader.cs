using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Microsoft.Extensions.Logging;

namespace Extension.Persistance.Concretes.Services.Marketplace;

/// <summary>
/// <see cref="MarketplaceListCatalog"/>'taki listeleme tool'larını sayfa sayfa çalıştırıp kayıtları toplar. İndirme
/// isteği beklerken çalıştığından kayıt, istek ve süre sınırı vardır; sınıra varılırsa okunanlar eksik işaretiyle döner.
/// </summary>
public sealed class MarketplaceListReader(
    IMarketplaceToolRouter toolRouter,
    ILogger<MarketplaceListReader> logger) : IMarketplaceListReader
{
    internal const int MaxRecords = 10_000;
    private const int MaxRequests = 200;
    private static readonly TimeSpan MaxDuration = TimeSpan.FromSeconds(75);
    private static readonly string[] CursorArguments = ["after", "nextPageToken"];

    public bool CanRead(string toolName) => MarketplaceListCatalog.Find(toolName) is not null;

    public async Task<MarketplaceListResult> ReadAllAsync(
        Guid companyId,
        string toolName,
        IReadOnlyList<string> argumentsList,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(argumentsList);

        var definition = MarketplaceListCatalog.Find(toolName)
            ?? throw new InvalidOperationException($"Tool listesi okunamaz: {toolName}");

        var state = new ReadState();
        foreach (var argumentsJson in argumentsList)
        {
            if (!await ReadListAsync(companyId, toolName, definition, argumentsJson, state, cancellationToken))
                break;
        }

        // İlk sayfa bile okunamadıysa dosya üretilmez; sonraki sayfada hata alındıysa okunanlar eksik olarak verilir.
        return new MarketplaceListResult(
            definition.Title,
            definition.Kind,
            state.Records,
            state.IsTruncated,
            state.PageCount == 0 ? state.ErrorMessage ?? "Liste okunamadı." : null);
    }

    /// <summary>Tek argüman setinin bütün sayfalarını okur; okuma tamamen durduysa false döner.</summary>
    private async Task<bool> ReadListAsync(
        Guid companyId,
        string toolName,
        MarketplaceListDefinition definition,
        string argumentsJson,
        ReadState state,
        CancellationToken cancellationToken)
    {
        var arguments = ParseArguments(argumentsJson);
        var paging = definition.Paging;
        var listRecordCount = 0;
        var pageIndex = 0;
        string? cursor = null;
        string? previousFirstRecord = null;

        while (true)
        {
            if (state.IsLimitReached(MaxRecords, MaxRequests, MaxDuration))
                return state.Stop();

            ApplyPaging(arguments, definition, pageIndex, listRecordCount, cursor);
            state.RequestCount++;

            var result = await toolRouter.ExecuteToolAsync(companyId, toolName, arguments.ToJsonString(), cancellationToken);
            if (!result.Success || string.IsNullOrWhiteSpace(result.DataJson))
                return state.Stop(result.ErrorMessage);

            MarketplaceListPage page;
            try
            {
                page = MarketplaceListPage.Parse(result.DataJson);
            }
            catch (JsonException ex)
            {
                logger.LogWarning(ex, "Liste yanıtı çözümlenemedi. Tool={ToolName}, Page={PageIndex}", toolName, pageIndex);
                return state.Stop();
            }

            state.PageCount++;
            state.IsTruncated |= page.IsTruncated;

            // Sayfa parametresini yok sayan sağlayıcı aynı sayfayı döndürür; sonsuz okunmaz, kayıtlar çoğalmaz.
            var firstRecord = page.Records.Count > 0 ? page.Records[0].GetRawText() : null;
            if (firstRecord is null || (pageIndex > 0 && firstRecord == previousFirstRecord))
                return true;

            state.Add(page.Records, MaxRecords);
            listRecordCount += page.Records.Count;
            pageIndex++;

            if (!HasNextPage(paging, page, result.TotalCount ?? page.TotalCount, listRecordCount, pageIndex))
                return true;

            previousFirstRecord = firstRecord;
            cursor = page.NextCursor;
        }
    }

    private static bool HasNextPage(MarketplacePaging paging, MarketplaceListPage page, int? totalCount, int readCount, int readPages)
    {
        if (paging.Mode == MarketplacePagingMode.None || page.HasMore == false)
            return false;

        if (paging.Mode == MarketplacePagingMode.Cursor)
            return page.HasMore == true && !string.IsNullOrWhiteSpace(page.NextCursor);

        if (page.HasMore == true)
            return true;

        if (totalCount is > 0)
            return readCount < totalCount;

        if (page.TotalPages is > 0)
            return readPages < page.TotalPages;

        // Toplam bildirilmiyorsa dolu gelen sayfanın devamı vardır.
        return paging.Size is null || page.Records.Count >= paging.Size;
    }

    private static void ApplyPaging(JsonObject arguments, MarketplaceListDefinition definition, int pageIndex, int readCount, string? cursor)
    {
        var paging = definition.Paging;

        // Sohbette yalnız sayı istenmiş olabilir; dışa aktarmada kayıtların kendisi gerekir.
        SetArgument(arguments, MarketplaceToolRouter.ResultViewArgument, MarketplaceToolRouter.ResultViewList);

        foreach (var flag in definition.ExtraFlags ?? [])
            SetArgument(arguments, flag, true);

        // Model listenin ortasından bir sayfa istemiş olabilir; okuma her zaman baştan başlar.
        foreach (var cursorArgument in CursorArguments)
            SetArgument(arguments, cursorArgument, null);

        if (paging.SizeArgument is not null && paging.Size is not null)
            SetArgument(arguments, paging.SizeArgument, paging.Size.Value);

        if (paging.PositionArgument is null)
            return;

        SetArgument(arguments, paging.PositionArgument, paging.Mode switch
        {
            MarketplacePagingMode.Page => paging.FirstPage + pageIndex,
            MarketplacePagingMode.Offset => readCount,
            MarketplacePagingMode.Cursor => cursor,
            _ => null
        });
    }

    /// <summary>Argüman adı modelden farklı harflerle gelebilir; aynı adın iki yazımı kalmaz.</summary>
    private static void SetArgument(JsonObject arguments, string name, JsonNode? value)
    {
        var existing = arguments.Where(item => item.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Select(item => item.Key).ToList();
        foreach (var key in existing)
            arguments.Remove(key);

        if (value is not null)
            arguments[name] = value;
    }

    private static JsonObject ParseArguments(string argumentsJson)
    {
        try
        {
            return JsonNode.Parse(string.IsNullOrWhiteSpace(argumentsJson) ? "{}" : argumentsJson) as JsonObject ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>Birden çok argüman seti için ortak sayaçlar ve toplanan kayıtlar.</summary>
    private sealed class ReadState
    {
        private readonly Stopwatch _stopwatch = Stopwatch.StartNew();

        public List<JsonElement> Records { get; } = [];
        public int RequestCount { get; set; }
        public int PageCount { get; set; }
        public bool IsTruncated { get; set; }
        public string? ErrorMessage { get; private set; }

        public bool IsLimitReached(int maxRecords, int maxRequests, TimeSpan maxDuration)
            => Records.Count >= maxRecords || RequestCount >= maxRequests || _stopwatch.Elapsed >= maxDuration;

        public void Add(IReadOnlyList<JsonElement> records, int maxRecords)
        {
            var remaining = maxRecords - Records.Count;
            Records.AddRange(records.Take(remaining));
            IsTruncated |= records.Count > remaining;
        }

        /// <summary>Okumayı yarıda keser: liste eksik işaretlenir.</summary>
        public bool Stop(string? errorMessage = null)
        {
            IsTruncated = true;
            ErrorMessage ??= errorMessage;
            return false;
        }
    }
}
