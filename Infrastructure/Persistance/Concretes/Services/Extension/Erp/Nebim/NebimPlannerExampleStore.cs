using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Application.Services.Nebim;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Persistance.Concretes.Services.Extension.Erp.Nebim;

/// <summary>
/// Eğitim dataset'indeki MSG_ prosedür örneklerini diskten okuyup token örtüşmesine göre arar.
/// Modelfile'a yalnızca birkaç örnek gömülebildiği için, tüm havuz burada retrieval ile kullanılır.
/// </summary>
public sealed class NebimPlannerExampleStore : INebimPlannerExampleStore
{
    private const string CacheKeyPrefix = "nebim-planner-examples:";
    private const int MinTokenLength = 3;
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(30);

    private static readonly char[] TokenSeparators =
        [' ', ',', '.', ';', ':', '?', '!', '\n', '\r', '\t', '(', ')', '"', '\'', '[', ']', '=', '_', '-'];

    /// <summary>
    /// Prosedür adı sorguda geçen bir tabloyla eşleşirse verilen ek puan.
    /// </summary>
    private const int TableMatchBonus = 5;

    /// <summary>
    /// Sorguda geçen iş kavramlarıyla eşleşen prosedür adı/deseni için ek puan.
    /// </summary>
    private const int DomainIntentBonus = 4;

    private static readonly (string IntentToken, string ProcedureToken)[] IntentProcedureMappings =
    [
        ("siparis", "order"),
        ("order", "order"),
        ("musteri", "curracc"),
        ("cari", "curracc"),
        ("customer", "curracc"),
        ("urun", "item"),
        ("stok", "stock"),
        ("product", "item")
    ];

    private readonly IOptions<NebimPlannerTrainingOptions> _options;
    private readonly IHostEnvironment _hostEnvironment;
    private readonly IMemoryCache _cache;
    private readonly ILogger<NebimPlannerExampleStore> _logger;

    public NebimPlannerExampleStore(
        IOptions<NebimPlannerTrainingOptions> options,
        IHostEnvironment hostEnvironment,
        IMemoryCache cache,
        ILogger<NebimPlannerExampleStore> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(hostEnvironment);
        ArgumentNullException.ThrowIfNull(cache);
        ArgumentNullException.ThrowIfNull(logger);

        _options = options;
        _hostEnvironment = hostEnvironment;
        _cache = cache;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<NebimPlannerProcedureExample>> FindSimilarAsync(
        Guid companyId,
        string message,
        IReadOnlyCollection<string> candidateTableNames,
        int maxResults,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(message) || maxResults <= 0)
            return [];

        var examples = await GetExamplesAsync(companyId, cancellationToken).ConfigureAwait(false);
        if (examples.Count == 0)
            return [];

        var messageTokens = Tokenize(message);
        if (messageTokens.Count == 0)
            return [];

        var tableNames = candidateTableNames.Count == 0
            ? []
            : candidateTableNames.ToHashSet(StringComparer.OrdinalIgnoreCase);

        return [.. examples
            .Select(example => new { Example = example, Score = Score(example, messageTokens, tableNames) })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .Take(maxResults)
            .Select(x => x.Example)];
    }

    /// <summary>
    /// En güncel dataset dosyasındaki prosedür örneklerini okur ve sonucu cache'ler.
    /// Dataset büyük olduğu için her istekte yeniden ayrıştırılması engellenir.
    /// </summary>
    private async Task<IReadOnlyList<NebimPlannerProcedureExample>> GetExamplesAsync(
        Guid companyId,
        CancellationToken cancellationToken)
    {
        var cacheKey = CacheKeyPrefix + companyId.ToString("N");
        if (_cache.TryGetValue(cacheKey, out IReadOnlyList<NebimPlannerProcedureExample>? cached) && cached is not null)
            return cached;

        var datasetPath = ResolveLatestDatasetPath(companyId);
        if (datasetPath is null)
        {
            _logger.LogWarning(
                "Nebim planner örnek dataset'i bulunamadı. CompanyId={CompanyId}",
                companyId);

            _cache.Set(cacheKey, (IReadOnlyList<NebimPlannerProcedureExample>)[], CacheDuration);
            return [];
        }

        var examples = await ReadExamplesAsync(datasetPath, cancellationToken).ConfigureAwait(false);

        _logger.LogInformation(
            "Nebim planner örnek havuzu yüklendi. CompanyId={CompanyId}, Count={Count}, Dataset={Dataset}",
            companyId,
            examples.Count,
            datasetPath);

        _cache.Set(cacheKey, examples, CacheDuration);
        return examples;
    }

    private string? ResolveLatestDatasetPath(Guid companyId)
    {
        var directory = ResolveOutputDirectory();
        if (!Directory.Exists(directory))
            return null;

        // Dataset dosya adi: nebim-planner-train-{companyId:N}-{timestamp}.jsonl
        var pattern = $"nebim-planner-train-{companyId:N}-*.jsonl";

        return Directory
            .EnumerateFiles(directory, pattern, SearchOption.TopDirectoryOnly)
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .FirstOrDefault();
    }

    private string ResolveOutputDirectory()
    {
        var configured = _options.Value.DatasetOutputDirectory;
        if (string.IsNullOrWhiteSpace(configured))
            configured = "App_Data/nebim-planner-training";

        return Path.IsPathRooted(configured)
            ? configured
            : Path.Combine(_hostEnvironment.ContentRootPath, configured);
    }

    /// <summary>
    /// JSONL dataset'inden yalnızca MSG_ prosedür örneklerini ayrıştırır.
    /// Bozuk satırlar sessizce atlanır; eğitim verisi opsiyonel bir zenginleştirmedir.
    /// </summary>
    private async Task<IReadOnlyList<NebimPlannerProcedureExample>> ReadExamplesAsync(
        string datasetPath,
        CancellationToken cancellationToken)
    {
        var examples = new List<NebimPlannerProcedureExample>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        await foreach (var line in File.ReadLinesAsync(datasetPath, cancellationToken).ConfigureAwait(false))
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            if (!TryParseProcedureExample(line, out var example))
                continue;

            if (seen.Add(example.ProcedureName))
                examples.Add(example);
        }

        return examples;
    }

    private static bool TryParseProcedureExample(string line, out NebimPlannerProcedureExample example)
    {
        example = null!;

        try
        {
            using var document = JsonDocument.Parse(line);

            if (!document.RootElement.TryGetProperty("messages", out var messages)
                || messages.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            string? assistantContent = null;
            foreach (var entry in messages.EnumerateArray())
            {
                if (!entry.TryGetProperty("role", out var role)
                    || !string.Equals(role.GetString(), "assistant", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                assistantContent = entry.TryGetProperty("content", out var content) ? content.GetString() : null;
                break;
            }

            if (string.IsNullOrWhiteSpace(assistantContent))
                return false;

            using var payload = JsonDocument.Parse(assistantContent);
            if (payload.RootElement.ValueKind != JsonValueKind.Object)
                return false;

            if (!payload.RootElement.TryGetProperty("planDraft", out var planDraft)
                || !planDraft.TryGetProperty("sourceProcedure", out var procedureName))
            {
                return false;
            }

            var name = procedureName.GetString();
            var sql = payload.RootElement.TryGetProperty("sqlDraft", out var sqlDraft) ? sqlDraft.GetString() : null;

            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(sql))
                return false;

            example = new NebimPlannerProcedureExample(name, sql);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>
    /// Prosedürü, sorudaki kelimeler ve aday tablo adlarıyla örtüşmesine göre puanlar.
    /// </summary>
    private static int Score(
        NebimPlannerProcedureExample example,
        IReadOnlyCollection<string> messageTokens,
        HashSet<string> tableNames)
    {
        var score = 0;

        var nameTokens = Tokenize(example.ProcedureName);
        foreach (var token in nameTokens)
        {
            if (messageTokens.Contains(token))
                score += 2;
        }

        foreach (var tableName in tableNames)
        {
            if (example.ProcedureSql.Contains(tableName, StringComparison.OrdinalIgnoreCase))
                score += TableMatchBonus;
        }

        foreach (var token in messageTokens)
        {
            if (example.ProcedureSql.Contains(token, StringComparison.OrdinalIgnoreCase))
                score++;
        }

        foreach (var (intentToken, procedureToken) in IntentProcedureMappings)
        {
            if (!messageTokens.Contains(intentToken))
                continue;

            if (example.ProcedureName.Contains(procedureToken, StringComparison.OrdinalIgnoreCase)
                || example.ProcedureSql.Contains(procedureToken, StringComparison.OrdinalIgnoreCase))
            {
                score += DomainIntentBonus;
            }
        }

        return score;
    }

    private static HashSet<string> Tokenize(string value) =>
        value
            .ToLowerInvariant()
            .Split(TokenSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(token => token.Length >= MinTokenLength)
            .ToHashSet(StringComparer.Ordinal);
}
