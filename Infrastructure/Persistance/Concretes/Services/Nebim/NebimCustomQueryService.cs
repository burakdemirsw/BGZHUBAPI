using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Nebim;
using Application.Repositories;
using Application.Services;
using Application.Services.Nebim;
using Dapper;
using Domain.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Nebim;

/// <summary>
/// Şema kataloğuna dayalı, AI'ın sadece plan ürettiği güvenli custom query motoru.
/// </summary>
public sealed class NebimCustomQueryService : INebimCustomQueryService
{
    private const int MaxCandidateTables = 6;
    private const int MaxColumnsPerTable = 60;
    private const int MaxPlanColumns = 12;
    private const int DefaultLimit = 100;
    private const int MaxLimit = 200;
    private const int DefaultDateRangeDays = 30;
    private const int CommandTimeoutSeconds = 45;
    private const int MaxJoinsPerTable =4;
    private const int MaxJoinDepth = 4;
    private const int MaxDisplayColumnsPerJoin = 8;
    private const string BaseTableAlias = "t0";
    private const int CategoryMatchBonus = 4;

    /// <summary>
    /// Soru bir olcum (satis, adet, ciro) istiyorsa hareket tablolarina verilen siralama avantaji.
    /// Referans tablolarinin (cdItem gibi) yanlislikla ana tablo secilmesini engeller.
    /// </summary>
    private const int FactTableBonus = 8;

    /// <summary>
    /// Prompt'a eklenecek en fazla few-shot örnek sayısı. Fazlası prompt'u şişirir ve maliyeti artırır.
    /// </summary>
    private const int MaxFewShotExamples = 6;

    /// <summary>
    /// Benzerlik sıralaması yapılabilmesi için veritabanından çekilen aday örnek havuzu.
    /// </summary>
    private const int FewShotCandidatePoolSize = 40;

    /// <summary>
    /// Prompt'a retrieval ile eklenecek en fazla MSG_ prosedür örneği.
    /// </summary>
    private const int MaxProcedureExamples = 3;

    /// <summary>
    /// Prompt'a eklenen prosedür SQL'i için karakter sınırı. Prosedürler çok uzun olabilir.
    /// </summary>
    private const int MaxProcedureExampleChars = 1500;

    /// <summary>
    /// Kullanicinin olcum/toplam istedigini gosteren, dile bagimsiz anahtar kelimeler.
    /// </summary>
    private static readonly string[] MetricIntentTokens =
    [
        "satis", "satilan", "satan", "sales", "selling", "sold", "sell",
        "siparis", "order", "fatura", "invoice", "sevk", "shipment",
        "adet", "miktar", "quantity", "qty", "amount", "ciro", "tutar", "total", "top", "best"
    ];

    /// <summary>
    /// Gercek is olcumu sayilan kolon adlari. Sadece 'sayisal tip' olmak yeterli degildir;
    /// CompanyCode, ItemTypeCode gibi kod kolonlari da sayisaldir ama toplanamaz.
    /// </summary>
    private static readonly string[] MeasureColumnHints =
    [
        "qty", "quantity", "adet", "miktar", "amount", "tutar", "price", "fiyat",
        "total", "netamount", "grossamount", "vat", "discount", "cost", "linetotal"
    ];

    /// <summary>
    /// Audit/teknik tarih kolonlari. Bir tabloyu hareket tablosu yapmaya yetmezler.
    /// </summary>
    private static readonly string[] AuditDateColumnHints =
    [
        "lastupdated", "createddate", "createdon", "modified", "updatedate", "updateddate", "rowversion"
    ];

    private static readonly HashSet<string> AllowedOperators = new(StringComparer.OrdinalIgnoreCase)
    {
        "eq", "ne", "gt", "gte", "lt", "lte", "contains", "startswith", "between"
    };

    private static readonly Dictionary<string, string> OperatorAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["="] = "eq",
        ["=="] = "eq",
        ["!="] = "ne",
        ["<>"] = "ne",
        [">"] = "gt",
        [">="] = "gte",
        ["<"] = "lt",
        ["<="] = "lte",
        ["equals"] = "eq",
        ["equal"] = "eq",
        ["like"] = "contains"
    };

    private static readonly Dictionary<string, string> AllowedAggregates = new(StringComparer.OrdinalIgnoreCase)
    {
        ["sum"] = "SUM",
        ["count"] = "COUNT",
        ["count_distinct"] = "COUNT_DISTINCT",
        ["min"] = "MIN",
        ["max"] = "MAX",
        ["avg"] = "AVG"
    };

    private static readonly string[] PreferredDateColumns =
    [
        "OrderDate", "InvoiceDate", "DocumentDate", "OperationDate", "ShipmentDate", "CreatedDate"
    ];

    private static readonly char[] TokenSeparators = [' ', ',', '.', ';', ':', '?', '!', '\n', '\r', '\t', '(', ')', '"', '\''];

    private readonly INebimSchemaObjectRepository _schemaObjectRepository;
    private readonly INebimSchemaCategoryRepository _schemaCategoryRepository;
    private readonly INebimSchemaCategoryMapRepository _schemaCategoryMapRepository;
    private readonly INebimSchemaColumnRepository _schemaColumnRepository;
    private readonly INebimSchemaRelationRepository _schemaRelationRepository;
    private readonly INebimCustomQueryExecutionLogRepository _executionLogRepository;
    private readonly INebimConnectionResolver _connectionResolver;
    private readonly ILlmPlannerClient _llmPlannerClient;
    private readonly INebimSchemaSemanticService _semanticService;
    private readonly INebimPlannerExampleStore _plannerExampleStore;
    private readonly ILogger<NebimCustomQueryService> _logger;

    public NebimCustomQueryService(
        INebimSchemaObjectRepository schemaObjectRepository,
        INebimSchemaCategoryRepository schemaCategoryRepository,
        INebimSchemaCategoryMapRepository schemaCategoryMapRepository,
        INebimSchemaColumnRepository schemaColumnRepository,
        INebimSchemaRelationRepository schemaRelationRepository,
        INebimCustomQueryExecutionLogRepository executionLogRepository,
        INebimConnectionResolver connectionResolver,
        ILlmPlannerClient llmPlannerClient,
        INebimSchemaSemanticService semanticService,
        INebimPlannerExampleStore plannerExampleStore,
        ILogger<NebimCustomQueryService> logger)
    {
        ArgumentNullException.ThrowIfNull(schemaObjectRepository);
        ArgumentNullException.ThrowIfNull(schemaCategoryRepository);
        ArgumentNullException.ThrowIfNull(schemaCategoryMapRepository);
        ArgumentNullException.ThrowIfNull(schemaColumnRepository);
        ArgumentNullException.ThrowIfNull(schemaRelationRepository);
        ArgumentNullException.ThrowIfNull(executionLogRepository);
        ArgumentNullException.ThrowIfNull(connectionResolver);
        ArgumentNullException.ThrowIfNull(llmPlannerClient);
        ArgumentNullException.ThrowIfNull(semanticService);
        ArgumentNullException.ThrowIfNull(plannerExampleStore);
        ArgumentNullException.ThrowIfNull(logger);

        _schemaObjectRepository = schemaObjectRepository;
        _schemaCategoryRepository = schemaCategoryRepository;
        _schemaCategoryMapRepository = schemaCategoryMapRepository;
        _schemaColumnRepository = schemaColumnRepository;
        _schemaRelationRepository = schemaRelationRepository;
        _executionLogRepository = executionLogRepository;
        _connectionResolver = connectionResolver;
        _llmPlannerClient = llmPlannerClient;
        _semanticService = semanticService;
        _plannerExampleStore = plannerExampleStore;
        _logger = logger;
    }

    /// <summary>
    /// Kullanıcı mesajını uçtan uca çalıştırır: aday tablo seçimi, plan üretimi/doğrulaması,
    /// güvenli SQL oluşturma, sorgu çalıştırma ve sonucu normalize etme adımlarını yürütür.
    /// </summary>
    /// <remarks>
    /// Akış özeti:
    /// 1) Mesaj ve companyId doğrulanır.
    /// 2) LoadCandidateTablesAsync ile izinli nesne/kolonlar yüklenir, mesaj tokenize edilir,
    ///    skorlanır ve en uygun aday tablo havuzu oluşturulur.
    /// 3) LLM'den JSON plan alınır; parse/doğrulama yapılır.
    /// 4) Plan tablo/kolon hatalıysa tek seferlik düzeltme denemesi yapılır.
    /// 5) Plan sanitize edilip SQL + parametre üretilir.
    /// 6) SQL çalıştırılır, satırlar DTO'ya dönüştürülür ve log kaydı atılır.
    /// </remarks>
    public async Task<NebimCustomQueryResult> TryExecuteAsync(
        Guid companyId,
        string message,
        AiRequestLogContext? logContext = null,
        CancellationToken cancellationToken = default)
    {
        if (companyId == Guid.Empty)
            throw new ArgumentException("CompanyId boş olamaz.", nameof(companyId));

        if (string.IsNullOrWhiteSpace(message))
            return NebimCustomQueryResult.Failed("Kullanıcı mesajı boş.");

        var candidates = await LoadCandidateTablesAsync(companyId, message, cancellationToken).ConfigureAwait(false);
        if (candidates.Count == 0)
            return NebimCustomQueryResult.Failed("Şema kataloğunda uygun tablo bulunamadı. Önce Nebim şema senkronizasyonu çalıştırılmalı.");

        var planJson = await GeneratePlanJsonAsync(companyId, message, candidates, null, logContext, cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(planJson))
            return NebimCustomQueryResult.Failed("Sorgu planı üretilemedi.");

        NebimQueryPlan? plan;
        try
        {
            plan = JsonSerializer.Deserialize<NebimQueryPlan>(planJson);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Nebim custom query planı parse edilemedi. CompanyId={CompanyId}", companyId);
            return NebimCustomQueryResult.Failed("Sorgu planı okunamadı.", planJson: planJson);
        }

        if (plan is null || string.IsNullOrWhiteSpace(plan.Table))
            return NebimCustomQueryResult.Failed("Sorgu planı geçersiz.", planJson: planJson);

        var table = FindCandidate(candidates, plan.Table);

        if (table is null)
        {
            // Model katalogda olmayan bir tablo uydurdu (örn. trOrderDetail). Gerçek tablo listesini
            // açıkça hatırlatarak tek bir düzeltme denemesi yap.
            _logger.LogWarning(
                "Nebim custom query planı izinsiz tablo içeriyor, düzeltme deneniyor. CompanyId={CompanyId}, Table={Table}",
                companyId,
                plan.Table);

            var retryJson = await GeneratePlanJsonAsync(
                    companyId,
                    message,
                    candidates,
                    BuildInvalidTableCorrection(plan.Table, candidates),
                    logContext,
                    cancellationToken)
                .ConfigureAwait(false);

            NebimQueryPlan? retryPlan = null;
            if (!string.IsNullOrWhiteSpace(retryJson))
            {
                try
                {
                    retryPlan = JsonSerializer.Deserialize<NebimQueryPlan>(retryJson);
                }
                catch (JsonException ex)
                {
                    _logger.LogWarning(ex, "Nebim custom query düzeltme planı parse edilemedi. CompanyId={CompanyId}", companyId);
                }
            }

            var retryTable = retryPlan is null ? null : FindCandidate(candidates, retryPlan.Table);
            if (retryPlan is null || retryTable is null)
            {
                var allowedNames = string.Join(", ", candidates.Select(c => c.Object.ObjectName));
                return NebimCustomQueryResult.Failed(
                    $"Plan içindeki tablo izinli değil: {plan.Table}. Kullanılabilir tablolar: {allowedNames}",
                    plan.Table,
                    planJson);
            }

            plan = retryPlan;
            table = retryTable;
            planJson = retryJson;
        }

        string sql;
        DynamicParameters parameters;
        try
        {
            SanitizePlan(plan, table, message);
            EnrichPlanWithCoreColumns(plan, table);
            (sql, parameters) = BuildSql(plan, table);
        }
        catch (InvalidOperationException ex)
        {
            // Plan geçersiz kolon içeriyor. Hatayı modele geri bildirip tek bir düzeltme denemesi yap.
            _logger.LogWarning(ex, "Nebim custom query planı doğrulanamadı, düzeltme deneniyor. CompanyId={CompanyId}", companyId);

            var correction = await BuildInvalidPlanCorrectionAsync(
                    companyId,
                    table,
                    ex.Message,
                    planJson,
                    cancellationToken)
                .ConfigureAwait(false);

            var repaired = await TryRepairPlanAsync(
                    companyId,
                    message,
                    candidates,
                    correction,
                    logContext,
                    cancellationToken)
                .ConfigureAwait(false);

            if (repaired is null)
                return NebimCustomQueryResult.Failed(ex.Message, table.Object.ObjectName, planJson);

            plan = repaired.Value.Plan;
            table = repaired.Value.Table;
            planJson = repaired.Value.PlanJson;

            try
            {
                SanitizePlan(plan, table, message);
                EnrichPlanWithCoreColumns(plan, table);
                (sql, parameters) = BuildSql(plan, table);
            }
            catch (InvalidOperationException retryEx)
            {
                _logger.LogWarning(retryEx, "Nebim custom query düzeltme planı da geçersiz. CompanyId={CompanyId}", companyId);
                return NebimCustomQueryResult.Failed(retryEx.Message, table.Object.ObjectName, planJson);
            }
        }

        var connectionString = await _connectionResolver.ResolveAsync(companyId, cancellationToken).ConfigureAwait(false);
        var stopwatch = Stopwatch.StartNew();

        try
        {
            await using var connection = new SqlConnection(connectionString);
            var command = new CommandDefinition(
                sql,
                parameters,
                commandTimeout: CommandTimeoutSeconds,
                cancellationToken: cancellationToken);

            var rows = (await connection.QueryAsync(command).ConfigureAwait(false)).ToList();
            stopwatch.Stop();

            return new NebimCustomQueryResult(
                true,
                table.Object.ObjectName,
                planJson,
                sql,
                JsonSerializer.Serialize(rows),
                rows.Count,
                (int)stopwatch.ElapsedMilliseconds,
                null);
        }
        catch (SqlException ex)
        {
            stopwatch.Stop();
            _logger.LogError(ex, "Nebim custom query çalıştırılamadı. CompanyId={CompanyId}, Table={Table}", companyId, table.Object.ObjectName);
            return NebimCustomQueryResult.Failed($"Sorgu çalıştırılamadı: {ex.Message}", table.Object.ObjectName, planJson);
        }
    }

    /// <summary>
    /// Şema kataloğundan kullanıcı mesajına en uygun ana tablo adaylarını seçer.
    /// </summary>
    /// <remarks>
    /// Çalışma şekli:
    /// 1) Company için izinli nesneler ve kolonlar çekilir.
    /// 2) Nesne/kolon adlarından eşanlamlı indeks üretilip mesaj token'lara ayrılır.
    /// 3) Her nesne skorlanır; ölçüm sorularında fact tablo gereksinimi kontrol edilir.
    /// 4) Gerekirse referans tablolar elenir, en yüksek skorlu sınırlı aday havuzu seçilir.
    /// 5) Seçilen adayların kolonları ve semantik eşleşmeleri prompt için hazırlanır.
    /// </remarks>
    private async Task<List<CandidateTable>> LoadCandidateTablesAsync(Guid companyId, string message, CancellationToken cancellationToken)
    {
        var objects = await _schemaObjectRepository
            .GetWhere(x => x.CompanyId == companyId && x.IsAllowed, tracking: false)
            .OrderByDescending(x => x.ProcedureCount)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (objects.Count == 0)
            return [];

        // Skorlama kolon adlarını da dikkate aldığı için tüm izinli kolonlar önce yüklenir.
        var allColumns = await _schemaColumnRepository
            .GetWhere(x => x.CompanyId == companyId && x.IsAllowed, tracking: false)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // Eşanlamlı sözlüğü katalogdaki BusinessName/ColumnName çiftlerinden türetilir.
        var synonyms = BuildSynonymIndex(objects, allColumns);
        var tokens = Tokenize(message, synonyms);
        var categoryScoreByObject = await BuildCategoryScoreIndexAsync(objects, tokens, cancellationToken).ConfigureAwait(false);

        var columnsByObject = allColumns
            .GroupBy(x => x.SchemaObjectId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var scored = objects
            .Select(o => new
            {
                Object = o,
                Score = ScoreObject(o, tokens, columnsByObject),
                CategoryScore = categoryScoreByObject.GetValueOrDefault(o.Id),
                IsFact = IsFactTable(o, columnsByObject)
            })
            .ToList();

        // Kullanici bir olcum sorduysa (en cok satan, toplam adet, ciro...) referans tablolari
        // ana tablo olamaz. Siralama avantaji yetmiyor; bu tablolar aday havuzundan tamamen cikarilir
        // ki model 'cdItem' gibi bir tabloyu secemesin. Aciklama kolonlarina JOIN ile yine erisilir.
        var requiresFact = RequiresFactTable(tokens);
        var factOnly = requiresFact && scored.Any(x => x.IsFact);

        if (factOnly)
        {
            _logger.LogInformation(
                "Nebim custom query ölçüm sorusu algılandı; referans tabloları ana tablo adaylığından çıkarıldı. CompanyId={CompanyId}",
                companyId);
        }

        var ranked = scored
            .Where(x => !factOnly || x.IsFact)
            .OrderByDescending(x => x.Score + x.CategoryScore + (x.IsFact && requiresFact ? FactTableBonus : 0))
            .ThenByDescending(x => x.Object.ProcedureCount)
            .Take(MaxCandidateTables)
            .Select(x => x.Object)
            .ToList();

        var objectIds = ranked.Select(x => x.Id).ToHashSet();

        var columns = allColumns
            .Where(x => objectIds.Contains(x.SchemaObjectId))
            .ToList();

        // Kavram sözlüğündeki kolonlar prompt'ta önceliklidir; kesilme riskine karşı öne alınır.
        var conceptMatches = await _semanticService
            .ResolveConceptColumnsAsync(
                companyId,
                columns.Select(c => c.ColumnName).ToHashSet(StringComparer.OrdinalIgnoreCase),
                cancellationToken)
            .ConfigureAwait(false);

        var conceptColumnNames = conceptMatches
            .SelectMany(m => m.Columns)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var relationsByObject = await LoadRelationsAsync(companyId, ranked, cancellationToken).ConfigureAwait(false);

        var result = ranked
            .Select(o =>
            {
                var tableColumns = columns
                    .Where(c => c.SchemaObjectId == o.Id)
                    .OrderBy(c => c.ColumnOrder)
                    .ToList();

                // Prompt'ta \u00f6nce \u00e7ekirdek kolonlar, ard\u0131ndan kavram s\u00f6zl\u00fc\u011f\u00fcndeki ve kalan kolonlar listelenir.
                // Sadece \u00e7ekirdek kolonlar g\u00f6sterilirse model ItemCode/Qty gibi kolonlar\u0131 g\u00f6remez ve uydurur.
                var promptColumns = tableColumns
                    .OrderByDescending(c => c.IsCoreColumn)
                    .ThenBy(c => c.IsCoreColumn ? c.CoreOrder : int.MaxValue)
                    .ThenByDescending(c => conceptColumnNames.Contains(c.ColumnName))
                    .ThenBy(c => c.ColumnOrder)
                    .Take(MaxColumnsPerTable)
                    .ToList();

                var coreColumns = tableColumns
                    .Where(c => c.IsCoreColumn)
                    .OrderBy(c => c.CoreOrder)
                    .ToList();

                var relations = relationsByObject.TryGetValue(o.Id, out var candidateRelations)
                    ? candidateRelations
                    : [];

                return new CandidateTable(o, tableColumns, promptColumns, coreColumns, relations);
            })
            .Where(x => x.PromptColumns.Count > 0)
            .ToList();

        _logger.LogInformation(
            "Nebim custom query aday tablolar. CompanyId={CompanyId}, Tables={Tables}",
            companyId,
            string.Join(", ", result.Select(x => x.Object.ObjectName)));

        return result;
    }

    private async Task<Dictionary<Guid, int>> BuildCategoryScoreIndexAsync(
        IReadOnlyCollection<NebimSchemaObject> objects,
        IReadOnlyCollection<string> tokens,
        CancellationToken cancellationToken)
    {
        if (objects.Count == 0 || tokens.Count == 0)
            return [];

        var objectIds = objects.Select(x => x.Id).ToHashSet();
        var maps = await _schemaCategoryMapRepository
            .GetWhere(x => objectIds.Contains(x.NebimSchemaObjectId), tracking: false)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (maps.Count == 0)
            return [];

        var categoryIds = maps.Select(x => x.NebimSchemaCategoryId).Distinct().ToList();
        var categories = await _schemaCategoryRepository
            .GetWhere(x => categoryIds.Contains(x.Id) && x.IsActive, tracking: false)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (categories.Count == 0)
            return [];

        var normalizedTokens = tokens
            .Select(Normalize)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var categoryScores = categories.ToDictionary(
            x => x.Id,
            x => ComputeCategoryScore(normalizedTokens, x),
            EqualityComparer<Guid>.Default);

        return maps
            .GroupBy(x => x.NebimSchemaObjectId)
            .ToDictionary(
                g => g.Key,
                g => g.Select(x => x.NebimSchemaCategoryId)
                    .Distinct()
                    .Sum(categoryId => categoryScores.GetValueOrDefault(categoryId)));
    }

    /// <summary>
    /// Aday tablolar için çok adımlı (multi-hop) izinli JOIN yollarını yükler.
    /// Böylece trOrderLine -&gt; trOrderHeader -&gt; cdCurrAcc -&gt; cdCurrAccDesc gibi zincirler çözülebilir.
    /// </summary>
    private async Task<Dictionary<Guid, List<CandidateRelation>>> LoadRelationsAsync(
        Guid companyId,
        IReadOnlyCollection<NebimSchemaObject> candidates,
        CancellationToken cancellationToken)
    {
        var allObjects = await _schemaObjectRepository
            .GetWhere(x => x.CompanyId == companyId && x.IsAllowed, tracking: false)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (allObjects.Count == 0)
            return [];

        var objectsByName = allObjects
            .GroupBy(x => x.ObjectName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var objectsById = allObjects.ToDictionary(x => x.Id);

        var relations = await _schemaRelationRepository
            .GetWhere(x => x.CompanyId == companyId && x.IsAllowed, tracking: false)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (relations.Count == 0)
            return [];

        var allColumns = await _schemaColumnRepository
            .GetWhere(x => x.CompanyId == companyId && x.IsAllowed, tracking: false)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var columnsByObject = allColumns
            .GroupBy(x => x.SchemaObjectId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var directedRelations = BuildDirectedRelations(relations, objectsByName);
        if (directedRelations.Count == 0)
            return [];

        var relationIndex = directedRelations
            .GroupBy(x => x.OwnerObjectId)
            .ToDictionary(
                g => g.Key,
                g => g
                    .OrderByDescending(ScoreDirectedRelation)
                    .ThenBy(x => x.Relation.TargetObjectName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(x => x.Relation.SourceColumnName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(x => x.Relation.TargetColumnName, StringComparer.OrdinalIgnoreCase)
                    .ToList());

        var result = new Dictionary<Guid, List<CandidateRelation>>();

        foreach (var candidate in candidates)
        {
            var paths = BuildCandidateRelationPaths(candidate, relationIndex, objectsById, columnsByObject);
            if (paths.Count > 0)
                result[candidate.Id] = paths;
        }

        return result;
    }

    /// <summary>
    /// FOREIGN KEY kayitlarini iki yone acarak yonlendirilmis iliski grafi olusturur.
    /// </summary>
    private static List<DirectedRelation> BuildDirectedRelations(
        IReadOnlyCollection<NebimSchemaRelation> relations,
        IReadOnlyDictionary<string, NebimSchemaObject> objectsByName)
    {
        var directed = new List<DirectedRelation>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var relation in relations)
        {
            if (!string.IsNullOrWhiteSpace(relation.SourceObjectName)
                && !string.IsNullOrWhiteSpace(relation.TargetObjectName)
                && objectsByName.ContainsKey(relation.SourceObjectName)
                && objectsByName.TryGetValue(relation.TargetObjectName, out var targetObject)
                && relation.SourceObjectId != targetObject.Id)
            {
                Add(relation.SourceObjectId, targetObject.Id, relation);
            }

            if (!objectsByName.TryGetValue(relation.TargetObjectName, out var reverseOwner))
                continue;

            if (!objectsByName.TryGetValue(relation.SourceObjectName, out var reverseTarget))
                continue;

            if (reverseOwner.Id == reverseTarget.Id)
                continue;

            Add(reverseOwner.Id, reverseTarget.Id, Invert(relation, reverseOwner.Id));
        }

        return directed;

        void Add(Guid ownerId, Guid targetObjectId, NebimSchemaRelation relation)
        {
            var key = $"{ownerId}|{relation.SourceColumnName}|{relation.TargetObjectName}|{relation.TargetColumnName}";
            if (seen.Add(key))
                directed.Add(new DirectedRelation(ownerId, targetObjectId, relation));
        }
    }

    private static List<CandidateRelation> BuildCandidateRelationPaths(
        NebimSchemaObject candidate,
        IReadOnlyDictionary<Guid, List<DirectedRelation>> relationIndex,
        IReadOnlyDictionary<Guid, NebimSchemaObject> objectsById,
        IReadOnlyDictionary<Guid, List<NebimSchemaColumn>> columnsByObject)
    {
        if (!relationIndex.TryGetValue(candidate.Id, out var firstHop) || firstHop.Count == 0)
            return [];

        var maxDepth = Math.Min(MaxJoinDepth, MaxJoinsPerTable);
        if (maxDepth <= 0)
            return [];

        var queue = new Queue<Guid>();
        var depthByObject = new Dictionary<Guid, int> { [candidate.Id] = 0 };
        var scoreByObject = new Dictionary<Guid, int> { [candidate.Id] = 0 };
        var parentByObject = new Dictionary<Guid, Guid>();
        var edgeByObject = new Dictionary<Guid, DirectedRelation>();

        queue.Enqueue(candidate.Id);

        while (queue.Count > 0)
        {
            var currentObjectId = queue.Dequeue();
            var currentDepth = depthByObject[currentObjectId];

            if (currentDepth >= maxDepth)
                continue;

            if (!relationIndex.TryGetValue(currentObjectId, out var outgoing))
                continue;

            foreach (var relation in outgoing)
            {
                var targetObjectId = relation.TargetObjectId;

                if (targetObjectId == candidate.Id)
                    continue;

                if (!objectsById.ContainsKey(targetObjectId))
                    continue;

                var nextDepth = currentDepth + 1;
                if (nextDepth > maxDepth)
                    continue;

                var nextScore = scoreByObject[currentObjectId] + ScoreDirectedRelation(relation);

                var shouldUpdate = !depthByObject.TryGetValue(targetObjectId, out var knownDepth)
                                   || nextDepth < knownDepth
                                   || (nextDepth == knownDepth
                                       && nextScore > scoreByObject.GetValueOrDefault(targetObjectId, int.MinValue));

                if (!shouldUpdate)
                    continue;

                depthByObject[targetObjectId] = nextDepth;
                scoreByObject[targetObjectId] = nextScore;
                parentByObject[targetObjectId] = currentObjectId;
                edgeByObject[targetObjectId] = relation;
                queue.Enqueue(targetObjectId);
            }
        }

        var discovered = depthByObject.Keys.Where(id => id != candidate.Id).ToList();
        if (discovered.Count == 0)
            return [];

        var result = new List<CandidateRelation>();
        var aliasByEdge = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var aliasIndex = 0;

        foreach (var targetObjectId in discovered)
        {
            if (!objectsById.TryGetValue(targetObjectId, out var targetObject))
                continue;

            var path = BuildRelationPath(targetObjectId, parentByObject, edgeByObject, aliasByEdge, ref aliasIndex);
            if (path.Count == 0 || path.Count > maxDepth)
                continue;

            var displayColumns = SelectDisplayColumns(targetObject.Id, columnsByObject);
            if (displayColumns.Count == 0)
                continue;

            result.Add(new CandidateRelation(targetObject, path, displayColumns));
        }

        // Aynı iki tablo arasında birden fazla FK varsa tekini değil tamamını aday ilişki olarak ekle.
        // Böylece CurrAccTypeCode yerine CurrAccCode gibi alternatif bağlar da kullanılabilir.
        if (relationIndex.TryGetValue(candidate.Id, out var directRelations) && directRelations.Count > 0)
        {
            foreach (var direct in directRelations)
            {
                if (!objectsById.TryGetValue(direct.TargetObjectId, out var targetObject))
                    continue;

                var displayColumns = SelectDisplayColumns(targetObject.Id, columnsByObject);
                if (displayColumns.Count == 0)
                    continue;

                var edgeKey = BuildEdgeKey(direct);
                if (!aliasByEdge.TryGetValue(edgeKey, out var alias))
                {
                    alias = $"j{++aliasIndex}";
                    aliasByEdge[edgeKey] = alias;
                }

                var directPath = new List<RelationPathStep> { new(direct.Relation, alias) };

                var exists = result.Any(r =>
                    r.TargetObject.Id == targetObject.Id
                    && r.Path.Count == 1
                    && r.Path[0].Relation.SourceColumnName.Equals(direct.Relation.SourceColumnName, StringComparison.OrdinalIgnoreCase)
                    && r.Path[0].Relation.TargetColumnName.Equals(direct.Relation.TargetColumnName, StringComparison.OrdinalIgnoreCase));

                if (!exists)
                    result.Add(new CandidateRelation(targetObject, directPath, displayColumns));
            }
        }

        return result
            .OrderBy(r => r.Path.Count)
            .ThenBy(r => r.TargetObject.ObjectName, StringComparer.OrdinalIgnoreCase)
            .Take(MaxColumnsPerTable)
            .ToList();
    }

    /// <summary>
    /// Aynı hedef tabloya giden birden fazla FK varsa daha güvenilir olan yolu öne alır.
    /// CurrAccCode=CurrAccCode gibi birebir kod eşleşmeleri, TypeCode eşleşmelerinden daha güçlüdür.
    /// </summary>
    private static int ScoreDirectedRelation(DirectedRelation relation)
    {
        var source = relation.Relation.SourceColumnName ?? string.Empty;
        var target = relation.Relation.TargetColumnName ?? string.Empty;

        var score = 0;

        if (source.Equals(target, StringComparison.OrdinalIgnoreCase))
            score += 120;

        if (source.Contains("CurrAccCode", StringComparison.OrdinalIgnoreCase)
            && target.Contains("CurrAccCode", StringComparison.OrdinalIgnoreCase))
        {
            score += 90;
        }

        if (source.EndsWith("Code", StringComparison.OrdinalIgnoreCase)
            && target.EndsWith("Code", StringComparison.OrdinalIgnoreCase))
        {
            score += 40;
        }

        if (source.EndsWith("ID", StringComparison.OrdinalIgnoreCase)
            && target.EndsWith("ID", StringComparison.OrdinalIgnoreCase))
        {
            score += 30;
        }

        if (source.Contains("TypeCode", StringComparison.OrdinalIgnoreCase)
            || target.Contains("TypeCode", StringComparison.OrdinalIgnoreCase))
        {
            score -= 15;
        }

        return score;
    }

    private static List<RelationPathStep> BuildRelationPath(
        Guid targetObjectId,
        IReadOnlyDictionary<Guid, Guid> parentByObject,
        IReadOnlyDictionary<Guid, DirectedRelation> edgeByObject,
        Dictionary<string, string> aliasByEdge,
        ref int aliasIndex)
    {
        var reversed = new List<RelationPathStep>();
        var current = targetObjectId;

        while (parentByObject.TryGetValue(current, out _))
        {
            if (!edgeByObject.TryGetValue(current, out var edge))
                break;

            var edgeKey = BuildEdgeKey(edge);
            if (!aliasByEdge.TryGetValue(edgeKey, out var alias))
            {
                alias = $"j{++aliasIndex}";
                aliasByEdge[edgeKey] = alias;
            }

            reversed.Add(new RelationPathStep(edge.Relation, alias));
            current = edge.OwnerObjectId;
        }

        reversed.Reverse();
        return reversed;
    }

    private static string BuildEdgeKey(DirectedRelation relation)
        => $"{relation.OwnerObjectId}|{relation.TargetObjectId}|{relation.Relation.SourceColumnName}|{relation.Relation.TargetObjectName}|{relation.Relation.TargetColumnName}";

    private static List<NebimSchemaColumn> SelectDisplayColumns(
        Guid objectId,
        IReadOnlyDictionary<Guid, List<NebimSchemaColumn>> columnsByObject)
    {
        if (!columnsByObject.TryGetValue(objectId, out var targetObjectColumns) || targetObjectColumns.Count == 0)
            return [];

        var displayColumns = targetObjectColumns
            .OrderByDescending(c => c.IsCoreColumn)
            .ThenByDescending(c => c.IsFilterable)
            .ThenByDescending(IsHighValueFilterColumn)
            .ThenBy(c => c.CoreOrder)
            .ThenBy(c => c.ColumnOrder)
            .Take(MaxDisplayColumnsPerJoin)
            .ToList();

        var joinDateColumn = targetObjectColumns
            .Where(c => c.IsDateField)
            .OrderBy(c => Array.FindIndex(
                PreferredDateColumns,
                p => p.Equals(c.ColumnName, StringComparison.OrdinalIgnoreCase)) is var index && index >= 0
                ? index
                : PreferredDateColumns.Length)
            .ThenBy(c => c.ColumnOrder)
            .FirstOrDefault();

        if (joinDateColumn is not null && !displayColumns.Contains(joinDateColumn))
            displayColumns.Add(joinDateColumn);

        foreach (var keyColumn in targetObjectColumns
                     .Where(c => IsHighValueFilterColumn(c))
                     .OrderBy(c => c.ColumnOrder))
        {
            if (displayColumns.Contains(keyColumn))
                continue;

            displayColumns.Add(keyColumn);
        }

        return displayColumns;
    }

    private static bool IsHighValueFilterColumn(NebimSchemaColumn column)
    {
        if (string.IsNullOrWhiteSpace(column.ColumnName))
            return false;

        if (!column.IsFilterable && !column.IsCoreColumn)
            return false;

        var name = column.ColumnName;

        return name.EndsWith("Code", StringComparison.OrdinalIgnoreCase)
               || name.EndsWith("ID", StringComparison.OrdinalIgnoreCase)
               || name.EndsWith("Key", StringComparison.OrdinalIgnoreCase)
               || name.Contains("Code", StringComparison.OrdinalIgnoreCase)
               || name.Contains("Name", StringComparison.OrdinalIgnoreCase)
               || name.Contains("Number", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Iliskiyi ters yone cevirir; boylece FK'nin hedefi olan tablo da JOIN baslatabilir.
    /// Uretilen nesne yalnizca bellekte kullanilir, veritabanina yazilmaz.
    /// </summary>
    private static NebimSchemaRelation Invert(NebimSchemaRelation relation, Guid ownerObjectId) => new()
    {
        Id = relation.Id,
        CompanyId = relation.CompanyId,
        SourceObjectId = ownerObjectId,
        SourceObjectName = relation.TargetObjectName,
        SourceColumnName = relation.TargetColumnName,
        TargetSchemaName = relation.TargetSchemaName,
        TargetObjectName = relation.SourceObjectName,
        TargetColumnName = relation.SourceColumnName,
        ConstraintName = relation.ConstraintName,
        IsAllowed = relation.IsAllowed,
        LastSyncedAt = relation.LastSyncedAt
    };

    /// <summary>
    /// Aday tablolari hareket / referans olarak gruplayip modele acikca sunar.
    /// Model boylece 'en cok satan urun' gibi sorularda referans tablosunu ana tablo secmez.
    /// </summary>
    private static void AppendTableGroups(StringBuilder builder, IReadOnlyList<CandidateTable> candidates)
    {
        var factTables = candidates.Where(IsFactCandidate).Select(c => c.Object.ObjectName).ToList();
        var dimensionTables = candidates.Where(c => !IsFactCandidate(c)).Select(c => c.Object.ObjectName).ToList();

        builder.AppendLine("TABLO GRUPLARI:");

        builder.Append("- HAREKET TABLOLARI (ölçüm ve tarih içerir; toplam, adet, ciro, 'en çok satan' gibi sorularda ana tablo BUNLARDAN biri olmalıdır): ");
        builder.AppendLine(factTables.Count == 0 ? "yok" : string.Join(", ", factTables));

        builder.Append("- REFERANS TABLOLARI (sadece tanım/açıklama içerir; asla toplama yapılmaz, yalnızca JOIN ile açıklama getirmek için kullanılır): ");
        builder.AppendLine(dimensionTables.Count == 0 ? "yok" : string.Join(", ", dimensionTables));

        builder.AppendLine("- 'En çok satan ürün' sorusunda ana tablo satış/sipariş hareket tablosudur; ürün adını referans tablosundan nokta notasyonuyla ekle.");
        builder.AppendLine("- sum/avg yalnızca ölçüm kolonlarına uygulanır. Kod, tip veya açıklama kolonlarına ASLA sum uygulama; adet saymak istiyorsan count kullan.");
    }

    /// <summary>
    /// Aday tablonun hareket tablosu olup olmadigini kolon nitelikleri uzerinden belirler.
    /// </summary>
    private static bool IsFactCandidate(CandidateTable candidate)
        => candidate.Columns.Any(IsBusinessDateColumn) && candidate.Columns.Any(IsMeasureColumn);

    /// <summary>
    /// Kolonun gercek bir is olcumu (toplanabilir miktar/tutar) olup olmadigini belirler.
    /// Sadece sayisal tip olmasi yetmez; cdItem.CompanyCode gibi kod kolonlari elenir.
    /// </summary>
    private static bool IsMeasureColumn(NebimSchemaColumn column)
    {
        if (!column.IsMetricSource)
            return false;

        var name = Normalize(column.ColumnName);

        // Kod/kimlik kolonlari sayisal olsa bile toplanamaz.
        if (name.EndsWith("code", StringComparison.Ordinal)
            || name.EndsWith("id", StringComparison.Ordinal)
            || name.EndsWith("no", StringComparison.Ordinal))
        {
            return false;
        }

        var businessName = Normalize(column.BusinessName ?? string.Empty);

        return MeasureColumnHints.Any(hint =>
            name.Contains(hint, StringComparison.Ordinal) || businessName.Contains(hint, StringComparison.Ordinal));
    }

    /// <summary>
    /// Kolonun is tarihi (siparis, fatura, sevk tarihi) olup olmadigini belirler.
    /// LastUpdatedDate gibi audit kolonlari haric tutulur.
    /// </summary>
    private static bool IsBusinessDateColumn(NebimSchemaColumn column)
    {
        if (!column.IsDateField)
            return false;

        var name = Normalize(column.ColumnName);

        return !AuditDateColumnHints.Any(hint => name.Contains(hint, StringComparison.Ordinal));
    }

    /// <summary>
    /// Tabloyu hareket (fact) ya da referans (dimension) olarak siniflandirir.
    /// Hareket tablolari hem tarih hem sayisal olcum kolonu tasir; referans tablolari tasimaz.
    /// </summary>
    private static bool IsFactTable(
        NebimSchemaObject schemaObject,
        IReadOnlyDictionary<Guid, List<NebimSchemaColumn>> columnsByObject)
    {
        if (!columnsByObject.TryGetValue(schemaObject.Id, out var columns))
            return false;

        return columns.Any(IsBusinessDateColumn) && columns.Any(IsMeasureColumn);
    }

    /// <summary>
    /// Kullanici toplam/olcum sordu mu? Sorduysa referans tablosu ana tablo olmamalidir.
    /// </summary>
    private static bool RequiresFactTable(IReadOnlyCollection<string> tokens)
        => tokens.Any(token => MetricIntentTokens.Any(intent =>
            token.Contains(intent, StringComparison.Ordinal) || intent.Contains(token, StringComparison.Ordinal)));

    /// <summary>
    /// Tabloyu adı, iş adı ve kolon adları üzerinden puanlar. Kolonlar da dikkate alınır; böylece
    /// 'ürün kodu' ve 'adet' isteyen bir soru, bu kolonları gerçekten barındıran tabloyu öne çıkarır.
    /// </summary>
    private static int ScoreObject(
        NebimSchemaObject schemaObject,
        IReadOnlyCollection<string> tokens,
        IReadOnlyDictionary<Guid, List<NebimSchemaColumn>> columnsByObject)
    {
        if (tokens.Count == 0)
            return 0;

        var haystack = Normalize(string.Join(
            ' ',
            schemaObject.ObjectName,
            schemaObject.BusinessName ?? string.Empty,
            schemaObject.Domain ?? string.Empty,
            schemaObject.Description ?? string.Empty));

        var score = tokens.Count(token => haystack.Contains(token, StringComparison.Ordinal)) * 3;

        if (!columnsByObject.TryGetValue(schemaObject.Id, out var columns))
            return score;

        var columnHaystack = Normalize(string.Join(
            ' ',
            columns.Select(c => $"{c.ColumnName} {c.BusinessName}")));

        return score + tokens.Count(token => columnHaystack.Contains(token, StringComparison.Ordinal));
    }

    private static int ComputeCategoryScore(IReadOnlyCollection<string> normalizedTokens, NebimSchemaCategory category)
    {
        var categoryTokens = TokenizeCategory(category);
        if (categoryTokens.Count == 0)
            return 0;

        var matchCount = normalizedTokens.Count(token =>
            categoryTokens.Any(categoryToken =>
                token.Contains(categoryToken, StringComparison.Ordinal)
                || categoryToken.Contains(token, StringComparison.Ordinal)));

        return matchCount == 0 ? 0 : (CategoryMatchBonus + matchCount);
    }

    private static HashSet<string> TokenizeCategory(NebimSchemaCategory category)
    {
        var tokens = new HashSet<string>(StringComparer.Ordinal);
        AddTokens(category.Name);
        AddTokens(category.Keywords ?? string.Empty);
        AddTokens(category.Description ?? string.Empty);
        return tokens;

        void AddTokens(string value)
        {
            foreach (var token in Normalize(value).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (token.Length >= 2)
                    tokens.Add(token);
            }
        }
    }

    /// <summary>
    /// Şema kataloğundaki iş adlarından Türkçe terim -> İngilizce şema terimi sözlüğü üretir.
    /// Örneğin BusinessName 'Ürün Kodu', ColumnName 'ItemCode' ise 'urun' -> 'item', 'kodu' -> 'code' eşlenir.
    /// Böylece eşanlamlılar kod içine gömülmek yerine katalog verisinden beslenir.
    /// </summary>
    private static Dictionary<string, HashSet<string>> BuildSynonymIndex(
        IReadOnlyCollection<NebimSchemaObject> objects,
        IReadOnlyCollection<NebimSchemaColumn> columns)
    {
        var index = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        foreach (var (businessName, schemaName) in columns
                     .Select(c => (c.BusinessName, c.ColumnName))
                     .Concat(objects.Select(o => (o.BusinessName, o.ObjectName))))
        {
            if (string.IsNullOrWhiteSpace(businessName) || string.IsNullOrWhiteSpace(schemaName))
                continue;

            var businessWords = SplitWords(businessName);
            var schemaWords = SplitWords(schemaName);

            if (businessWords.Count == 0 || schemaWords.Count == 0)
                continue;

            foreach (var businessWord in businessWords)
            {
                if (!index.TryGetValue(businessWord, out var targets))
                {
                    targets = new HashSet<string>(StringComparer.Ordinal);
                    index[businessWord] = targets;
                }

                foreach (var schemaWord in schemaWords)
                    targets.Add(schemaWord);
            }
        }

        return index;
    }

    /// <summary>
    /// Bir adı kelimelere ayırır. CamelCase şema adları da bölünür (ItemCode -> item, code).
    /// </summary>
    private static List<string> SplitWords(string value)
    {
        var words = new List<string>();
        var builder = new StringBuilder();

        for (var i = 0; i < value.Length; i++)
        {
            var current = value[i];

            if (!char.IsLetterOrDigit(current))
            {
                AppendWord(words, builder);
                continue;
            }

            // CamelCase sınırı: küçük harften büyük harfe geçiş yeni kelime başlatır.
            if (char.IsUpper(current) && builder.Length > 0 && char.IsLower(value[i - 1]))
                AppendWord(words, builder);

            builder.Append(current);
        }

        AppendWord(words, builder);
        return words;

        static void AppendWord(List<string> words, StringBuilder builder)
        {
            if (builder.Length >= 3)
                words.Add(Normalize(builder.ToString()));

            builder.Clear();
        }
    }

    /// <summary>
    /// Türkçe karakterleri ASCII karşılıklarına indirger; kullanıcı 'urun' yazsa da 'ürün' ile eşleşir.
    /// </summary>
    private static string Normalize(string value)
    {
        var builder = new StringBuilder(value.Length);

        foreach (var character in value.ToLowerInvariant())
        {
            builder.Append(character switch
            {
                'ı' or 'î' => 'i',
                'ğ' => 'g',
                'ü' or 'û' => 'u',
                'ş' => 's',
                'ö' => 'o',
                'ç' => 'c',
                'â' => 'a',
                _ => character
            });
        }

        return builder.ToString();
    }

    /// <summary>
    /// Mesajı token'lara ayırır ve katalogdan türetilen sözlükle şema terimlerini ekler.
    /// </summary>
    private static List<string> Tokenize(string message, IReadOnlyDictionary<string, HashSet<string>> synonyms)
    {
        var tokens = new HashSet<string>(StringComparer.Ordinal);

        foreach (var raw in Normalize(message)
                     .Split(TokenSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (raw.Length < 3)
                continue;

            tokens.Add(raw);

            if (synonyms.TryGetValue(raw, out var mapped))
            {
                foreach (var synonym in mapped)
                    tokens.Add(synonym);
            }
        }

        return [.. tokens];
    }

    private static CandidateTable? FindCandidate(IReadOnlyList<CandidateTable> candidates, string? tableName)
    {
        if (string.IsNullOrWhiteSpace(tableName))
            return null;

        var name = tableName.Trim();

        // Model bazen 'dbo.trOrderLine' gibi şemalı ad döndürüyor; son parçayı kullan.
        var separatorIndex = name.LastIndexOf('.');
        if (separatorIndex >= 0 && separatorIndex < name.Length - 1)
            name = name[(separatorIndex + 1)..];

        name = name.Trim('[', ']', ' ');

        return candidates.FirstOrDefault(x =>
            string.Equals(x.Object.ObjectName, name, StringComparison.OrdinalIgnoreCase));
    }

    private static string BuildInvalidTableCorrection(string? invalidTable, IReadOnlyList<CandidateTable> candidates)
    {
        var builder = new StringBuilder();
        builder.AppendLine("ÖNCEKİ DENEME HATALI:");
        builder.Append("- '").Append(invalidTable).AppendLine("' adında bir tablo veritabanında YOKTUR. Bu adı uydurdun.");
        builder.AppendLine("- Sadece aşağıdaki tablolardan birini 'table' alanına yaz. Başka hiçbir ad kabul edilmez:");

        foreach (var candidate in candidates)
        {
            builder.Append("  * ").Append(candidate.Object.ObjectName);
            if (!string.IsNullOrWhiteSpace(candidate.Object.BusinessName))
                builder.Append(" (").Append(candidate.Object.BusinessName).Append(')');
            builder.AppendLine();
        }

        builder.AppendLine("- İstediğin kolon bu tabloların hiçbirinde yoksa {\"table\":\"\"} döndür.");
        return builder.ToString();
    }

    private async Task<string> BuildInvalidPlanCorrectionAsync(
        Guid companyId,
        CandidateTable table,
        string error,
        string? previousPlanJson,
        CancellationToken cancellationToken)
    {
        var builder = new StringBuilder();
        builder.AppendLine("ÖNCEKİ DENEME HATALI:");
        builder.Append("- Hata: ").AppendLine(error);

        if (!string.IsNullOrWhiteSpace(previousPlanJson))
            builder.Append("- Reddedilen plan: ").AppendLine(previousPlanJson);

        builder.AppendLine("- Kullandığın kolon seçtiğin tabloda yok. Aynı planı tekrar üretme.");
        builder.AppendLine("- ÖNEMLİ: 'HedefTablo.Kolon' biçimini SADECE seçtiğin ana tablonun 'İLİŞKİLİ TABLOLAR' bloğunda açıkça listelenen satırlar için kullanabilirsin. Orada görmediğin bir tablo/kolon çiftini yazma.");
        builder.Append("- Ana tablo (" ).Append(table.Object.ObjectName).AppendLine(") için geçerli kolonlar:");
        builder.AppendLine("  * " + string.Join(", ", table.Columns.Select(c => c.ColumnName).Take(60)));

        var semanticColumns = table.Columns
            .Select(c => c.ColumnName)
            .Concat(table.Relations.SelectMany(r => r.DisplayColumns.Select(c => c.ColumnName)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var conceptMatches = await _semanticService
            .ResolveConceptColumnsAsync(companyId, semanticColumns, cancellationToken)
            .ConfigureAwait(false);

        if (conceptMatches.Count > 0)
        {
            builder.AppendLine("- Kavram karşılıkları (yalnızca bunları kullan):");
            foreach (var match in conceptMatches)
                builder.Append("  * ").Append(match.Concept).Append(": ").AppendLine(string.Join(", ", match.Columns));
        }

        if (table.Relations.Count > 0)
        {
            builder.AppendLine("- İlişkili tablolardan seçilebilen kolonlar (yalnızca bu kombinasyonlar geçerli):");
            foreach (var relation in table.Relations)
            {
                builder.Append("  * ").Append(relation.TargetObject.ObjectName).Append(": ")
                    .AppendLine(string.Join(", ", relation.DisplayColumns.Select(c => c.ColumnName)));

                builder.Append("    - JOIN yolu: ")
                    .AppendLine(DescribeRelationPath(table.Object.ObjectName, relation));
            }
        }

        builder.AppendLine("- metrics kolonu ile groupBy kolonu aynı ana tablodan gelmelidir. Ürün bazında miktar toplamı istendiğinde, hem ürün kodunu hem miktarı içeren tabloyu 'table' alanına seç.");
        builder.AppendLine("- Sipariş satırı detayları (ürün kodu, miktar) sipariş başlığında değil, sipariş satırı tablosundadır.");
        builder.AppendLine("- sum/avg yalnızca [HAREKET TABLOSU] etiketli tabloların 'TOPLANABİLİR ÖLÇÜM KOLONLARI' satırındaki kolonlara uygulanabilir. Kod/tip/açıklama kolonuna toplama yapma.");
        builder.AppendLine("- Uygun kolon hiçbir izinli tabloda yoksa {\"table\":\"\"} döndür.");
        return builder.ToString();
    }

    /// <summary>
    /// Geçersiz plan hatasını modele geri bildirip tek bir düzeltme planı üretmeyi dener.
    /// </summary>
    private async Task<(NebimQueryPlan Plan, CandidateTable Table, string PlanJson)?> TryRepairPlanAsync(
        Guid companyId,
        string message,
        IReadOnlyList<CandidateTable> candidates,
        string correction,
        AiRequestLogContext? logContext,
        CancellationToken cancellationToken)
    {
        var retryJson = await GeneratePlanJsonAsync(companyId, message, candidates, correction, logContext, cancellationToken)
            .ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(retryJson))
            return null;

        NebimQueryPlan? retryPlan;
        try
        {
            retryPlan = JsonSerializer.Deserialize<NebimQueryPlan>(retryJson);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Nebim custom query düzeltme planı parse edilemedi. CompanyId={CompanyId}", companyId);
            return null;
        }

        if (retryPlan is null)
            return null;

        var retryTable = FindCandidate(candidates, retryPlan.Table);
        return retryTable is null ? null : (retryPlan, retryTable, retryJson);
    }

    /// <summary>
    /// LLM için planner talimatını üretir, opsiyonel düzeltme notunu ekler ve plan JSON çıktısını alır.
    /// Başarısız durumda null döner.
    /// </summary>
    private async Task<string?> GeneratePlanJsonAsync(
        Guid companyId,
        string message,
        IReadOnlyList<CandidateTable> candidates,
        string? correction,
        AiRequestLogContext? logContext,
        CancellationToken cancellationToken)
    {
        var instructions = await BuildPlannerInstructionsAsync(companyId, message, candidates, cancellationToken).ConfigureAwait(false);

        if (!string.IsNullOrWhiteSpace(correction))
            instructions = $"{instructions}{Environment.NewLine}{correction}";
        var result = await _llmPlannerClient
            .GeneratePlanJsonAsync(message, instructions, logContext, cancellationToken)
            .ConfigureAwait(false);

        if (!result.Success || string.IsNullOrWhiteSpace(result.PlanJson))
        {
            _logger.LogWarning(
                "Nebim custom query planı alınamadı. Provider={Provider}, Fallback={Fallback}, Error={Error}",
                result.Provider,
                result.UsedFallback,
                result.Error);
            return null;
        }

        _logger.LogInformation(
            "Nebim custom query planı üretildi. Provider={Provider}, Model={Model}, Fallback={Fallback}",
            result.Provider,
            result.Model,
            result.UsedFallback);

        return result.PlanJson;
    }

    private async Task<string> BuildPlannerInstructionsAsync(
        Guid companyId,
        string message,
        IReadOnlyList<CandidateTable> candidates,
        CancellationToken cancellationToken)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Sen bir Nebim ERP raporlama planlayıcısısın. Kullanıcı isteğini SADECE aşağıdaki JSON şemasında bir sorgu planına çevir.");
        builder.AppendLine("Asla SQL yazma. Asla açıklama ekleme. Sadece tek bir JSON nesnesi döndür.");
        builder.AppendLine("Sadece JSON döndür; markdown, yorum veya ek metin üretme.");
        builder.AppendLine("DIALECT: T-SQL");
        builder.AppendLine();
        builder.AppendLine("JSON şeması:");
        builder.AppendLine("""
{
  "table": "izinli tablo adı",
  "columns": ["kolon", "..."],
  "groupBy": ["kolon", "..."],
  "metrics": [{ "aggregate": "sum|count|count_distinct|min|max|avg", "column": "kolon", "alias": "ad" }],
  "filters": [{ "column": "kolon", "operator": "eq|ne|gt|gte|lt|lte|contains|startswith|between", "value": "deger", "value2": "between icin ikinci deger" }],
  "sort": [{ "column": "kolon veya metric alias", "direction": "asc|desc" }],
  "limit": 100
}
""");
        builder.AppendLine();
        builder.AppendLine("Kurallar:");
        builder.AppendLine("- Sadece table/columns/groupBy/metrics/filters/sort/limit alanlarını döndür.");
        builder.AppendLine("- SQL, JOIN, alt sorgu, markdown veya açıklama yazma.");
        builder.AppendLine("- table alanında yalnızca aşağıda verilen tablo adlarından birini kullan.");
        builder.AppendLine("- Ana tablo kolonu düz yazılır; ilişkili tablo kolonu yalnızca 'HedefTablo.Kolon' biçiminde yazılır.");
        builder.AppendLine("- 'HedefTablo.Kolon' kullanımı SADECE seçilen ana tablonun ilişkili tablolar listesiyle sınırlıdır.");
        builder.AppendLine("- filter.operator yalnızca eq|ne|gt|gte|lt|lte|contains|startswith|between olabilir.");
        builder.AppendLine("- metrics varsa columns içindeki her kolon groupBy içinde de olmalı.");
        builder.AppendLine("- metrics ve groupBy kolonları aynı ana tablodan gelmeli.");
        builder.AppendLine("- 'en son' / 'latest' için tarih kolonunda sort=desc ve limit=1 kullan.");
        builder.AppendLine("- Tarih filtresi formatı: yyyy-MM-dd.");
        builder.AppendLine($"- limit en fazla {MaxLimit} olabilir.");
        builder.AppendLine($"- Kullanıcı tarih belirtmezse tarih filtresi ekleme; sistem son {DefaultDateRangeDays} günü otomatik uygular.");
        builder.AppendLine("- Kullanıcı isteğinde ürün+sipariş+müşteri birlikte geçiyorsa bu üç anlamı birlikte taşıyan plan kur: ürün için ItemCode, sipariş için OrderDate/OrderNumber, müşteri için CurrAccCode veya ilişkili müşteri adı kolonu.");
        builder.AppendLine("- Nokta notasyonunda tablo adını kısaltma; listede nasıl geçiyorsa birebir kullan.");
        builder.AppendLine("- Uygun kolon hiçbir izinli tabloda yoksa {\"table\":\"\"} döndür.");
        builder.AppendLine();
        builder.AppendLine("Tarih bağlamı:");
        builder.AppendLine($"- Bugünün tarihi: {DateTime.Today:yyyy-MM-dd}");
        builder.AppendLine("- 'son 2 gün', 'bugün', 'bu hafta', 'geçen ay' gibi ifadeleri bugünün tarihine göre hesapla. Kendi eğitim tarihini asla kullanma.");
        builder.AppendLine($"- Örnek: 'son 2 gün' -> between {DateTime.Today.AddDays(-1):yyyy-MM-dd} ve {DateTime.Today:yyyy-MM-dd}");
        builder.AppendLine();
        builder.AppendLine("Kolon anlam eşleştirme (çok önemli):");
        await AppendColumnSemanticsAsync(builder, companyId, candidates).ConfigureAwait(false);
        builder.AppendLine("- Kullanıcının verdiği değeri ASLA anlamına uymayan bir kolonla eşleştirme. Ürün kodunu müşteri koduyla, müşteri kodunu ürün koduyla eşleştirmek kesinlikle yasaktır.");
        builder.AppendLine("- Yukarıda listelenmeyen bir kolon adı UYDURMA. Genel SQL bilginden gelen kolon adlarını değil, sadece bu listedekileri kullan.");
        builder.AppendLine("- İstenen kısıt için uygun kolon seçtiğin tabloda yoksa, o kolonu içeren başka bir izinli tablo seç. Hiçbiri yoksa {\"table\":\"\"} döndür.");
        builder.AppendLine();
        builder.Append("KULLANILABİLİR TABLOLAR (table alanına SADECE bu adlardan biri yazılabilir): ");
        builder.AppendLine(string.Join(", ", candidates.Select(c => c.Object.ObjectName)));
        builder.AppendLine("Bu listede olmayan bir tablo adı yazarsan plan reddedilir. Tablo adını tahmin etme, kısaltma veya türetme.");
        builder.AppendLine();
        AppendTableGroups(builder, candidates);
        builder.AppendLine();
        builder.AppendLine("İzinli tablolar ve kolonlar:");

        foreach (var candidate in candidates)
        {
            builder.AppendLine();
            builder.Append("Tablo: ").Append(candidate.Object.ObjectName);
            if (!string.IsNullOrWhiteSpace(candidate.Object.BusinessName))
                builder.Append(" (").Append(candidate.Object.BusinessName).Append(')');
            builder.Append(IsFactCandidate(candidate) ? "  [HAREKET TABLOSU]" : "  [REFERANS TABLOSU]");
            builder.AppendLine();

            if (IsFactCandidate(candidate))
            {
                var metricColumns = candidate.Columns
                    .Where(c => c.IsMetricSource)
                    .Select(c => c.ColumnName)
                    .Take(MaxDisplayColumnsPerJoin)
                    .ToList();

                if (metricColumns.Count > 0)
                {
                    builder.Append("  TOPLANAB\u0130L\u0130R \u00D6L\u00C7\u00DCM KOLONLARI (sum/avg sadece bunlarla kullanılabilir): ");
                    builder.AppendLine(string.Join(", ", metricColumns));
                }
            }

            foreach (var column in candidate.PromptColumns)
            {
                builder.Append("  - ").Append(column.ColumnName).Append(" [").Append(column.DataType).Append(']');
                if (!string.IsNullOrWhiteSpace(column.BusinessName))
                    builder.Append(" : ").Append(column.BusinessName);
                builder.AppendLine();
            }

            if (candidate.PromptColumns.Count < candidate.Columns.Count)
                builder.AppendLine($"  (bu tabloda toplam {candidate.Columns.Count} kolon var, yukarıda en sık kullanılanlar listelendi)");

            if (candidate.CoreColumns.Count > 0)
            {
                builder.Append("  ZORUNLU ÇEKİRDEK KOLONLAR (kullanıcı aksini söylemedikçe columns içine mutlaka ekle): ");
                builder.AppendLine(string.Join(", ", candidate.CoreColumns.Select(c => c.ColumnName)));
            }

            if (candidate.Relations.Count > 0)
            {
                builder.AppendLine("  İLİŞKİLİ TABLOLAR (bu kolonları nokta notasyonuyla kullanabilirsin):");

                foreach (var relation in candidate.Relations)
                {
                    builder
                        .Append("    * ")
                        .Append(relation.TargetObject.ObjectName);

                    if (!string.IsNullOrWhiteSpace(relation.TargetObject.BusinessName))
                        builder.Append(" (").Append(relation.TargetObject.BusinessName).Append(')');

                    builder
                        .Append(" -- ")
                        .Append(DescribeRelationPath(candidate.Object.ObjectName, relation))
                        .AppendLine();

                    foreach (var column in relation.DisplayColumns)
                    {
                        builder
                            .Append("      - ")
                            .Append(relation.TargetObject.ObjectName)
                            .Append('.')
                            .Append(column.ColumnName);

                        if (!string.IsNullOrWhiteSpace(column.BusinessName))
                            builder.Append(" : ").Append(column.BusinessName);

                        builder.AppendLine();
                    }
                }
            }
        }

        await AppendFewShotExamplesAsync(builder, companyId, message, candidates, cancellationToken).ConfigureAwait(false);
        await AppendProcedureExamplesAsync(builder, companyId, message, candidates, cancellationToken).ConfigureAwait(false);

        return builder.ToString();
    }

    /// <summary>
    /// Kavram -&gt; kolon eşleştirmelerini şema kataloğundaki gerçek kolon adlarından üretir.
    /// Böylece modele veritabanında olmayan bir kolon adı (örn. Qty) asla önerilmez.
    /// </summary>
    private async Task AppendColumnSemanticsAsync(StringBuilder builder, Guid companyId, IReadOnlyList<CandidateTable> candidates)
    {
        var availableColumns = candidates
            .SelectMany(c => c.PromptColumns)
            .Select(c => c.ColumnName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var matches = await _semanticService
            .ResolveConceptColumnsAsync(companyId, availableColumns)
            .ConfigureAwait(false);

        foreach (var match in matches)
            builder.Append("- ").Append(match.Concept).Append(" -> ").AppendLine(string.Join(" veya ", match.Columns));
    }

    /// <summary>
    /// Modelin \u00fcretti\u011fi planda se\u00e7ilen tabloda bulunmayan kolonlar\u0131 temizler.
    /// Filtreler kritik oldu\u011fu i\u00e7in temizlenmez; ge\u00e7ersiz filtre kolonu hata olarak kal\u0131r.
    /// </summary>
    private static void SanitizePlan(NebimQueryPlan plan, CandidateTable table, string message)
    {
        NormalizePlanColumnReferences(plan, table, message);
        ApplyRelativeDateIntentFilters(plan, table, message);
        NormalizeLatestIntentArtifacts(plan, table, message);
        RemoveUnrequestedDateFiltersForLatestQuery(plan, table, message);
        ValidateFilterPayloads(plan);

        var requestedColumns = (plan.Columns ?? [])
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim())
            .ToList();

        var requestedSortColumns = (plan.Sort ?? [])
            .Where(s => !string.IsNullOrWhiteSpace(s.Column))
            .Select(s => s.Column.Trim())
            .ToList();

        var allowed = new HashSet<string>(
            table.Columns.Select(c => c.ColumnName),
            StringComparer.OrdinalIgnoreCase);

        // Model ana tabloyu da niteleyerek yazabilir (örn. trOrderHeader.OrderDate); ResolveColumn bunu
        // zaten çözüyor, doğrulama da aynı biçimi kabul etmeli.
        foreach (var column in table.Columns.ToList())
            allowed.Add($"{table.Object.ObjectName}.{column.ColumnName}");

        foreach (var relation in table.Relations)
        {
            foreach (var column in relation.DisplayColumns)
                allowed.Add($"{relation.TargetObject.ObjectName}.{column.ColumnName}");
        }

        var hasMetrics = plan.Metrics is { Count: > 0 };

        // Aggregate planlarda gruplama/metrik kolonu sessizce d\u00fc\u015f\u00fcr\u00fcl\u00fcrse sorgu anlams\u0131z sonu\u00e7 \u00fcretir;
        // bu y\u00fczden ge\u00e7ersiz kolon hata olarak bildirilir.
        if (hasMetrics)
        {
            var invalidGroupBy = (plan.GroupBy ?? [])
                .Where(g => !string.IsNullOrWhiteSpace(g) && !allowed.Contains(g.Trim()))
                .Select(g => g.Trim())
                .ToList();

            var invalidMetrics = plan.Metrics!
                .Where(m => !string.IsNullOrWhiteSpace(m.Column) && !allowed.Contains(m.Column.Trim()))
                .Select(m => m.Column!.Trim())
                .ToList();

            var invalid = invalidGroupBy.Concat(invalidMetrics).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (invalid.Count > 0)
            {
                throw new InvalidOperationException(
                    $"'{table.Object.ObjectName}' tablosunda bulunmayan kolon(lar) kullanıldı: {string.Join(", ", invalid)}. " +
                    "Bu kolonlar başka bir tabloda olabilir; ilgili tabloyu veya izinli JOIN ilişkisini kullanın.");
            }

            ValidateAggregateColumns(plan, table);
        }

        plan.Columns = FilterKnown(plan.Columns, allowed);
        plan.GroupBy = FilterKnown(plan.GroupBy, allowed);

        if (requestedColumns.Count > 0 && (plan.Columns is null || plan.Columns.Count == 0))
        {
            throw new InvalidOperationException(
                $"Plan kolonları seçilen tabloda bulunamadı: {string.Join(", ", requestedColumns)}. " +
                "İlişkili tablo kolonları için 'HedefTablo.Kolon' kullanın (örn. trOrderHeader.CurrAccDescription)." );
        }

        if (plan.Sort is not { Count: > 0 })
            return;

        // Sort, kolon ad\u0131 ya da metric alias olabilir; ikisi de tan\u0131nm\u0131yorsa d\u00fc\u015f\u00fcr\u00fcl\u00fcr.
        var metricAliases = new HashSet<string>(
            (plan.Metrics ?? []).Select(m => SanitizeAlias(m.Alias, $"{m.Aggregate}_{m.Column}")),
            StringComparer.OrdinalIgnoreCase);

        plan.Sort = plan.Sort
            .Where(s => !string.IsNullOrWhiteSpace(s.Column)
                        && (allowed.Contains(s.Column.Trim()) || metricAliases.Contains(s.Column.Trim())))
            .ToList();

        if (requestedSortColumns.Count > 0 && plan.Sort.Count == 0)
        {
            throw new InvalidOperationException(
                $"Plan sıralama kolonu çözümlenemedi: {string.Join(", ", requestedSortColumns)}. " +
                "Sıralama için seçilen tabloda bulunan bir kolon veya metric alias kullanın.");
        }
    }

    private static void ApplyRelativeDateIntentFilters(NebimQueryPlan plan, CandidateTable table, string message)
    {
        if (!TryResolveRelativeDateRange(message, out var startDate, out var endDate))
            return;

        plan.Filters ??= [];

        var touchedDateFilter = false;

        foreach (var filter in plan.Filters)
        {
            if (!ResolveDateColumnSafe(filter.Column, table))
                continue;

            touchedDateFilter = true;

            if (startDate.Date == endDate.Date)
            {
                filter.Operator = "eq";
                filter.Value = startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                filter.Value2 = null;
            }
            else
            {
                filter.Operator = "between";
                filter.Value = startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                filter.Value2 = endDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            }
        }

        if (touchedDateFilter)
            return;

        var preferredDateColumn = ResolveLatestSortColumn(table);
        if (string.IsNullOrWhiteSpace(preferredDateColumn))
            return;

        plan.Filters.Add(new NebimQueryPlanFilter
        {
            Column = preferredDateColumn,
            Operator = startDate.Date == endDate.Date ? "eq" : "between",
            Value = startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Value2 = startDate.Date == endDate.Date
                ? null
                : endDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        });
    }

    private static bool TryResolveRelativeDateRange(string message, out DateTime startDate, out DateTime endDate)
    {
        startDate = default;
        endDate = default;

        if (string.IsNullOrWhiteSpace(message))
            return false;

        var normalized = Normalize(message);
        var today = DateTime.Today;

        if (IsTodayIntent(normalized)
            || normalized.Contains("today", StringComparison.Ordinal))
        {
            startDate = today;
            endDate = today;
            return true;
        }

        if (normalized.Contains("dun", StringComparison.Ordinal)
            || normalized.Contains("yesterday", StringComparison.Ordinal))
        {
            startDate = today.AddDays(-1);
            endDate = today.AddDays(-1);
            return true;
        }

        if (normalized.Contains("bu hafta", StringComparison.Ordinal)
            || normalized.Contains("this week", StringComparison.Ordinal))
        {
            var offset = ((int)today.DayOfWeek + 6) % 7;
            startDate = today.AddDays(-offset);
            endDate = today;
            return true;
        }

        return false;
    }

    private static bool IsTodayIntent(string normalizedMessage)
    {
        if (string.IsNullOrWhiteSpace(normalizedMessage))
            return false;

        if (normalizedMessage.Contains("bugun", StringComparison.Ordinal)
            || normalizedMessage.Contains("bu gun", StringComparison.Ordinal)
            || normalizedMessage.Contains("bugn", StringComparison.Ordinal)
            || normalizedMessage.Contains("buggn", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (var token in normalizedMessage.Split(TokenSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (token.Length is < 4 or > 7)
                continue;

            if (token.StartsWith("bug", StringComparison.Ordinal)
                && token.EndsWith("n", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static void NormalizeLatestIntentArtifacts(NebimQueryPlan plan, CandidateTable table, string message)
    {
        if (!IsLatestIntent(message) || plan.Filters is not { Count: > 0 })
            return;

        var normalizedFilters = new List<NebimQueryPlanFilter>(plan.Filters.Count);
        var removedLatestFilter = false;

        foreach (var filter in plan.Filters)
        {
            var token = GetColumnToken(filter.Column);
            var valueLooksLikeColumn = !string.IsNullOrWhiteSpace(filter.Value)
                && filter.Value.Trim().Equals(token, StringComparison.OrdinalIgnoreCase);

            var hasLatestAggregateOperator = string.Equals(filter.Operator, "max", StringComparison.OrdinalIgnoreCase)
                                           || string.Equals(filter.Operator, "min", StringComparison.OrdinalIgnoreCase);

            var looksDateLike = ResolveDateColumnSafe(filter.Column, table)
                                || token.Contains("date", StringComparison.OrdinalIgnoreCase);

            if ((hasLatestAggregateOperator || valueLooksLikeColumn) && looksDateLike)
            {
                removedLatestFilter = true;
                continue;
            }

            normalizedFilters.Add(filter);
        }

        if (!removedLatestFilter)
            return;

        plan.Filters = normalizedFilters;
        plan.Limit = 1;

        if (HasDateSortDesc(plan, table))
            return;

        var latestSortColumn = ResolveLatestSortColumn(table);
        if (string.IsNullOrWhiteSpace(latestSortColumn))
            return;

        plan.Sort ??= [];
        plan.Sort.Insert(0, new NebimQueryPlanSort
        {
            Column = latestSortColumn,
            Direction = "desc"
        });
    }

    private static bool HasDateSortDesc(NebimQueryPlan plan, CandidateTable table)
    {
        return (plan.Sort ?? [])
            .Where(s => !string.IsNullOrWhiteSpace(s.Column))
            .Any(s => ResolveDateColumnSafe(s.Column, table)
                      && string.Equals(s.Direction, "desc", StringComparison.OrdinalIgnoreCase));
    }

    private static string? ResolveLatestSortColumn(CandidateTable table)
    {
        foreach (var preferred in PreferredDateColumns)
        {
            var relationPreferred = table.Relations
                .SelectMany(r => r.DisplayColumns.Select(c => (Relation: r, Column: c)))
                .FirstOrDefault(x => x.Column.ColumnName.Equals(preferred, StringComparison.OrdinalIgnoreCase));

            if (relationPreferred.Relation is not null)
                return $"{relationPreferred.Relation.TargetObject.ObjectName}.{relationPreferred.Column.ColumnName}";

            var basePreferred = table.Columns.FirstOrDefault(c =>
                c.IsDateField && c.ColumnName.Equals(preferred, StringComparison.OrdinalIgnoreCase));

            if (basePreferred is not null)
                return basePreferred.ColumnName;
        }

        var relationDate = table.Relations
            .SelectMany(r => r.DisplayColumns.Select(c => (Relation: r, Column: c)))
            .FirstOrDefault(x => x.Column.IsDateField);

        if (relationDate.Relation is not null)
            return $"{relationDate.Relation.TargetObject.ObjectName}.{relationDate.Column.ColumnName}";

        var baseDate = table.Columns.FirstOrDefault(c => c.IsDateField);
        return baseDate?.ColumnName;
    }

    private static void ValidateFilterPayloads(NebimQueryPlan plan)
    {
        foreach (var filter in plan.Filters ?? [])
        {
            if (ContainsSqlFragment(filter.Value) || ContainsSqlFragment(filter.Value2))
            {
                throw new InvalidOperationException(
                    $"'{filter.Column}' filtresinde SQL benzeri ifade tespit edildi. " +
                    "filters.value yalnızca ham değer içermeli; SELECT/alt sorgu kullanılamaz.");
            }
        }
    }

    private static void RemoveUnrequestedDateFiltersForLatestQuery(NebimQueryPlan plan, CandidateTable table, string message)
    {
        if (plan.Filters is not { Count: > 0 })
            return;

        if (!IsLatestIntent(message) || HasExplicitDateIntent(message))
            return;

        var hasDateSortDesc = (plan.Sort ?? [])
            .Where(s => !string.IsNullOrWhiteSpace(s.Column))
            .Any(s => ResolveDateColumnSafe(s.Column, table)
                      && string.Equals(s.Direction, "desc", StringComparison.OrdinalIgnoreCase));

        if (!hasDateSortDesc)
            return;

        plan.Filters = plan.Filters
            .Where(f => !ResolveDateColumnSafe(f.Column, table))
            .ToList();
    }

    private static bool ResolveDateColumnSafe(string? columnName, CandidateTable table)
    {
        if (string.IsNullOrWhiteSpace(columnName))
            return false;

        var normalized = NormalizeColumnReference(columnName, table);
        var dotIndex = normalized.LastIndexOf('.');
        var token = dotIndex >= 0 ? normalized[(dotIndex + 1)..] : normalized;

        var baseColumn = table.Columns.FirstOrDefault(c => c.ColumnName.Equals(token, StringComparison.OrdinalIgnoreCase));
        if (baseColumn is not null)
            return baseColumn.IsDateField;

        var relationColumn = table.Relations
            .SelectMany(r => r.DisplayColumns)
            .FirstOrDefault(c => c.ColumnName.Equals(token, StringComparison.OrdinalIgnoreCase));

        return relationColumn is not null && relationColumn.IsDateField;
    }

    private static bool IsLatestIntent(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return false;

        var normalized = Normalize(message);
        return normalized.Contains("en son", StringComparison.Ordinal)
               || normalized.Contains("son ", StringComparison.Ordinal)
               || normalized.Contains("latest", StringComparison.Ordinal)
               || normalized.Contains("last", StringComparison.Ordinal)
               || normalized.Contains("most recent", StringComparison.Ordinal);
    }

    private static bool HasExplicitDateIntent(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return false;

        var normalized = Normalize(message);

        if (normalized.Any(char.IsDigit))
            return true;

        return normalized.Contains("bugun", StringComparison.Ordinal)
               || normalized.Contains("dun", StringComparison.Ordinal)
               || normalized.Contains("hafta", StringComparison.Ordinal)
               || normalized.Contains("ay", StringComparison.Ordinal)
               || normalized.Contains("yil", StringComparison.Ordinal)
               || normalized.Contains("today", StringComparison.Ordinal)
               || normalized.Contains("yesterday", StringComparison.Ordinal)
               || normalized.Contains("week", StringComparison.Ordinal)
               || normalized.Contains("month", StringComparison.Ordinal)
               || normalized.Contains("year", StringComparison.Ordinal);
    }

    private static bool ContainsSqlFragment(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var text = value.Trim();
        var normalized = text.ToLowerInvariant();

        if (normalized.Contains("select ", StringComparison.Ordinal)
            || normalized.Contains(" from ", StringComparison.Ordinal)
            || normalized.Contains(" where ", StringComparison.Ordinal)
            || normalized.Contains(" order by ", StringComparison.Ordinal)
            || normalized.Contains(" group by ", StringComparison.Ordinal)
            || normalized.Contains(" having ", StringComparison.Ordinal)
            || normalized.Contains(" limit ", StringComparison.Ordinal)
            || normalized.Contains(" union ", StringComparison.Ordinal)
            || normalized.Contains(" join ", StringComparison.Ordinal)
            || normalized.Contains("--", StringComparison.Ordinal)
            || normalized.Contains(';', StringComparison.Ordinal)
            || normalized.StartsWith("(select", StringComparison.Ordinal)
            || normalized.Contains("(select", StringComparison.Ordinal))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Modelin ilişki kolonlarını çoğu zaman tablo nitelemesi olmadan üretmesi nedeniyle,
    /// tekil eşleşen JOIN kolonlarını "Tablo.Kolon" biçimine yükseltir.
    /// </summary>
    private static void NormalizePlanColumnReferences(NebimQueryPlan plan, CandidateTable table, string message)
    {
        if (plan.Columns is { Count: > 0 })
        {
            for (var i = 0; i < plan.Columns.Count; i++)
                plan.Columns[i] = NormalizeColumnReference(plan.Columns[i], table);
        }

        if (plan.GroupBy is { Count: > 0 })
        {
            for (var i = 0; i < plan.GroupBy.Count; i++)
                plan.GroupBy[i] = NormalizeColumnReference(plan.GroupBy[i], table);
        }

        if (plan.Metrics is { Count: > 0 })
        {
            foreach (var metric in plan.Metrics)
                metric.Column = NormalizeColumnReference(metric.Column, table);
        }

        if (plan.Filters is { Count: > 0 })
        {
            foreach (var filter in plan.Filters)
            {
                filter.Operator = NormalizeOperator(filter.Operator);
                filter.Column = NormalizeFilterColumnReference(filter.Column, filter.Value, table, message);
            }
        }

        if (plan.Sort is not { Count: > 0 })
            return;

        var metricAliases = new HashSet<string>(
            (plan.Metrics ?? []).Select(m => SanitizeAlias(m.Alias, $"{m.Aggregate}_{m.Column}")),
            StringComparer.OrdinalIgnoreCase);

        foreach (var sort in plan.Sort)
        {
            if (string.IsNullOrWhiteSpace(sort.Column))
                continue;

            var trimmed = sort.Column.Trim();
            if (metricAliases.Contains(trimmed))
                continue;

            sort.Column = NormalizeColumnReference(trimmed, table);
        }

        ApplyCustomerNameFallback(plan, table, message);
    }

    private static void ApplyCustomerNameFallback(NebimQueryPlan plan, CandidateTable table, string message)
    {
        if (!IsCustomerNameIntent(message))
            return;

        var preferredNameColumn = ResolvePreferredCustomerNameColumn(table);
        if (string.IsNullOrWhiteSpace(preferredNameColumn))
            return;

        if (plan.Columns is { Count: > 0 })
        {
            for (var i = 0; i < plan.Columns.Count; i++)
            {
                var token = GetColumnToken(plan.Columns[i]);
                if (LooksLikeCustomerIdentifierToken(token))
                    plan.Columns[i] = preferredNameColumn;
            }
        }

        if (plan.GroupBy is { Count: > 0 })
        {
            for (var i = 0; i < plan.GroupBy.Count; i++)
            {
                var token = GetColumnToken(plan.GroupBy[i]);
                if (LooksLikeCustomerIdentifierToken(token))
                    plan.GroupBy[i] = preferredNameColumn;
            }
        }
    }

    private static bool IsCustomerNameIntent(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return false;

        var normalized = Normalize(message);
        var asksCustomer = normalized.Contains("musteri", StringComparison.Ordinal)
                           || normalized.Contains("cari", StringComparison.Ordinal)
                           || normalized.Contains("customer", StringComparison.Ordinal);

        var asksName = normalized.Contains("ad", StringComparison.Ordinal)
                       || normalized.Contains("isim", StringComparison.Ordinal)
                       || normalized.Contains("name", StringComparison.Ordinal)
                       || normalized.Contains("soyad", StringComparison.Ordinal)
                       || normalized.Contains("fullname", StringComparison.Ordinal);

        return asksCustomer && asksName;
    }

    private static bool LooksLikeCustomerIdentifierToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return false;

        if (token.Equals("ContactID", StringComparison.OrdinalIgnoreCase)
            || token.Equals("ContactId", StringComparison.OrdinalIgnoreCase)
            || token.Equals("CurrAccCode", StringComparison.OrdinalIgnoreCase)
            || token.Equals("CurrAccID", StringComparison.OrdinalIgnoreCase)
            || token.Equals("CurrAccId", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return token.Contains("Contact", StringComparison.OrdinalIgnoreCase)
               && LooksLikeIdentifierColumn(token);
    }

    private static string? ResolvePreferredCustomerNameColumn(CandidateTable table)
    {
        var relationColumns = table.Relations
            .SelectMany(r => r.DisplayColumns.Select(c => (Relation: r, Column: c)))
            .ToList();

        string? FindByColumn(string columnName)
            => relationColumns
                .Where(x => x.Column.ColumnName.Equals(columnName, StringComparison.OrdinalIgnoreCase))
                .OrderBy(x => x.Relation.TargetObject.ObjectName.Equals("cdCurrAcc", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(x => x.Relation.TargetObject.ObjectName, StringComparer.OrdinalIgnoreCase)
                .Select(x => $"{x.Relation.TargetObject.ObjectName}.{x.Column.ColumnName}")
                .FirstOrDefault();

        return FindByColumn("FirstLastName")
               ?? FindByColumn("FullName")
               ?? FindByColumn("ContactName")
               ?? FindByColumn("CurrAccDescription")
               ?? FindByColumn("FirstName");
    }

    private static string NormalizeColumnReference(string? columnName, CandidateTable table)
    {
        if (string.IsNullOrWhiteSpace(columnName))
            return string.Empty;

        var trimmed = columnName.Trim();
        var separatorIndex = trimmed.IndexOf('.', StringComparison.Ordinal);
        if (separatorIndex > 0)
        {
            var targetName = trimmed[..separatorIndex].Trim();
            var targetColumnName = trimmed[(separatorIndex + 1)..].Trim();

            if (table.Object.ObjectName.Equals(targetName, StringComparison.OrdinalIgnoreCase)
                && table.Columns.Any(c => c.ColumnName.Equals(targetColumnName, StringComparison.OrdinalIgnoreCase)))
            {
                return $"{table.Object.ObjectName}.{targetColumnName}";
            }

            var relation = table.Relations.FirstOrDefault(r =>
                r.TargetObject.ObjectName.Equals(targetName, StringComparison.OrdinalIgnoreCase)
                && r.DisplayColumns.Any(c => c.ColumnName.Equals(targetColumnName, StringComparison.OrdinalIgnoreCase)));

            if (relation is not null)
                return $"{relation.TargetObject.ObjectName}.{targetColumnName}";

            var relationByTarget = table.Relations.FirstOrDefault(r =>
                r.TargetObject.ObjectName.Equals(targetName, StringComparison.OrdinalIgnoreCase));

            if (relationByTarget is not null)
            {
                var semanticMatchInRelation = relationByTarget.DisplayColumns.FirstOrDefault(c =>
                    MatchesSemanticColumn(c, CanonicalizeColumnIdentifier(targetColumnName)));

                if (semanticMatchInRelation is not null)
                    return $"{relationByTarget.TargetObject.ObjectName}.{semanticMatchInRelation.ColumnName}";

                if (targetColumnName.Contains("date", StringComparison.OrdinalIgnoreCase)
                    || targetColumnName.Contains("time", StringComparison.OrdinalIgnoreCase))
                {
                    var preferredDate = ResolvePreferredDateColumnForRelation(relationByTarget);
                    if (!string.IsNullOrWhiteSpace(preferredDate))
                        return preferredDate;
                }
            }

            var resolvedQualified = TryResolveColumnReference(targetColumnName, table);
            return resolvedQualified ?? trimmed;
        }

        if (table.Columns.Any(c => c.ColumnName.Equals(trimmed, StringComparison.OrdinalIgnoreCase)))
            return trimmed;

        var matches = table.Relations
            .Where(r => r.DisplayColumns.Any(c => c.ColumnName.Equals(trimmed, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        if (matches.Count == 1)
            return $"{matches[0].TargetObject.ObjectName}.{trimmed}";

        return TryResolveColumnReference(trimmed, table) ?? trimmed;
    }

    private static string? ResolvePreferredDateColumnForRelation(CandidateRelation relation)
    {
        foreach (var preferred in PreferredDateColumns)
        {
            var preferredMatch = relation.DisplayColumns.FirstOrDefault(c =>
                c.ColumnName.Equals(preferred, StringComparison.OrdinalIgnoreCase));

            if (preferredMatch is not null)
                return $"{relation.TargetObject.ObjectName}.{preferredMatch.ColumnName}";
        }

        var dateColumn = relation.DisplayColumns.FirstOrDefault(c => c.IsDateField)
                         ?? relation.DisplayColumns.FirstOrDefault(c =>
                             c.ColumnName.Contains("Date", StringComparison.OrdinalIgnoreCase));

        return dateColumn is null
            ? null
            : $"{relation.TargetObject.ObjectName}.{dateColumn.ColumnName}";
    }

    private static string NormalizeFilterColumnReference(string? columnName, string? value, CandidateTable table, string message)
    {
        var normalized = NormalizeColumnReference(columnName, table);

        if (TryResolvePreferredOrderDateColumn(normalized, table, message) is { } preferredOrderDate)
            normalized = preferredOrderDate;

        if (!LooksLikeBusinessCodeValue(value))
            return normalized;

        var token = GetColumnToken(normalized);
        if (!LooksLikeIdentifierColumn(token))
            return normalized;

        var preferred = TryResolvePreferredCodeColumn(table, token);
        return preferred ?? normalized;
    }

    private static string? TryResolvePreferredOrderDateColumn(string normalizedColumn, CandidateTable table, string message)
    {
        if (string.IsNullOrWhiteSpace(normalizedColumn) || string.IsNullOrWhiteSpace(message))
            return null;

        var normalizedMessage = Normalize(message);
        var asksOrder = normalizedMessage.Contains("siparis", StringComparison.Ordinal)
                        || normalizedMessage.Contains("order", StringComparison.Ordinal)
                        || normalizedMessage.Contains("satis", StringComparison.Ordinal)
                        || normalizedMessage.Contains("sale", StringComparison.Ordinal);

        if (!asksOrder)
            return null;

        var token = GetColumnToken(normalizedColumn);
        var dateLike = token.Contains("date", StringComparison.OrdinalIgnoreCase)
                       || token.Contains("updated", StringComparison.OrdinalIgnoreCase)
                       || token.Contains("created", StringComparison.OrdinalIgnoreCase);

        if (!dateLike)
            return null;

        var orderHeaderRelation = table.Relations.FirstOrDefault(r =>
            r.TargetObject.ObjectName.Equals("trOrderHeader", StringComparison.OrdinalIgnoreCase)
            && r.DisplayColumns.Any(c => c.ColumnName.Equals("OrderDate", StringComparison.OrdinalIgnoreCase)));

        if (orderHeaderRelation is null)
            return null;

        if (normalizedColumn.StartsWith("trStock.", StringComparison.OrdinalIgnoreCase)
            || token.Equals("DocumentDate", StringComparison.OrdinalIgnoreCase)
            || token.Equals("LastUpdatedDate", StringComparison.OrdinalIgnoreCase)
            || token.Equals("CreatedDate", StringComparison.OrdinalIgnoreCase))
        {
            return "trOrderHeader.OrderDate";
        }

        return null;
    }

    private static string GetColumnToken(string columnReference)
    {
        if (string.IsNullOrWhiteSpace(columnReference))
            return string.Empty;

        var trimmed = columnReference.Trim();
        var separatorIndex = trimmed.LastIndexOf('.');
        return separatorIndex >= 0 && separatorIndex < trimmed.Length - 1
            ? trimmed[(separatorIndex + 1)..]
            : trimmed;
    }

    private static bool LooksLikeIdentifierColumn(string columnName)
    {
        if (string.IsNullOrWhiteSpace(columnName))
            return false;

        return columnName.EndsWith("Id", StringComparison.OrdinalIgnoreCase)
               || columnName.EndsWith("ID", StringComparison.OrdinalIgnoreCase)
               || columnName.EndsWith("Code", StringComparison.OrdinalIgnoreCase)
               || columnName.EndsWith("No", StringComparison.OrdinalIgnoreCase)
               || columnName.EndsWith("Number", StringComparison.OrdinalIgnoreCase)
               || columnName.EndsWith("Key", StringComparison.OrdinalIgnoreCase)
               || columnName.Contains("Identity", StringComparison.OrdinalIgnoreCase);
    }

    private static bool LooksLikeBusinessCodeValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var trimmed = value.Trim();
        var hasLetter = trimmed.Any(char.IsLetter);
        var hasDigit = trimmed.Any(char.IsDigit);

        return trimmed.Contains('-', StringComparison.Ordinal)
               || (hasLetter && hasDigit && trimmed.Length >= 4);
    }

    private static string? TryResolvePreferredCodeColumn(CandidateTable table, string sourceToken)
    {
        var itemCodeBase = table.Columns.FirstOrDefault(c =>
            c.ColumnName.Equals("ItemCode", StringComparison.OrdinalIgnoreCase));
        if (itemCodeBase is not null)
            return itemCodeBase.ColumnName;

        var itemCodeRelations = table.Relations
            .Where(r => r.DisplayColumns.Any(c => c.ColumnName.Equals("ItemCode", StringComparison.OrdinalIgnoreCase)))
            .Select(r => $"{r.TargetObject.ObjectName}.ItemCode")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (itemCodeRelations.Count == 1)
            return itemCodeRelations[0];

        if (itemCodeRelations.Count > 1)
        {
            var narrowedItemCode = itemCodeRelations
                .Where(c => c.Contains("OrderLine", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (sourceToken.Contains("OrderLine", StringComparison.OrdinalIgnoreCase) && narrowedItemCode.Count > 0)
                return narrowedItemCode[0];

            return itemCodeRelations[0];
        }

        var codeCandidates = table.Columns
            .Where(c => c.ColumnName.EndsWith("Code", StringComparison.OrdinalIgnoreCase))
            .Select(c => c.ColumnName)
            .Concat(table.Relations.SelectMany(r => r.DisplayColumns
                .Where(c => c.ColumnName.EndsWith("Code", StringComparison.OrdinalIgnoreCase))
                .Select(c => $"{r.TargetObject.ObjectName}.{c.ColumnName}")))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (codeCandidates.Count == 1)
            return codeCandidates[0];

        if (codeCandidates.Count > 1)
        {
            var narrowed = codeCandidates
                .Where(c => c.Contains("OrderLine", StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (sourceToken.Contains("OrderLine", StringComparison.OrdinalIgnoreCase) && narrowed.Count > 0)
                return narrowed[0];

            return codeCandidates[0];
        }

        return null;
    }

    private static string? TryResolveColumnReference(string columnName, CandidateTable table)
    {
        var requested = CanonicalizeColumnIdentifier(columnName);
        if (string.IsNullOrWhiteSpace(requested))
            return null;

        var wantsNameLike = requested.Contains("name", StringComparison.Ordinal)
                            || requested.Contains("fullname", StringComparison.Ordinal)
                            || requested.Contains("firstlastname", StringComparison.Ordinal)
                            || requested.Contains("soyad", StringComparison.Ordinal)
                            || requested.Contains("ad", StringComparison.Ordinal);

        if (wantsNameLike)
        {
            var preferredNameColumns = table.Relations
                .SelectMany(r => r.DisplayColumns.Select(c => (Relation: r, Column: c)))
                .Where(x => x.Column.ColumnName.Equals("CurrAccDescription", StringComparison.OrdinalIgnoreCase)
                            || x.Column.ColumnName.Equals("FirstLastName", StringComparison.OrdinalIgnoreCase)
                            || x.Column.ColumnName.Equals("FullName", StringComparison.OrdinalIgnoreCase)
                            || x.Column.ColumnName.Equals("FirstName", StringComparison.OrdinalIgnoreCase)
                            || x.Column.ColumnName.Equals("LastName", StringComparison.OrdinalIgnoreCase))
                .Select(x => $"{x.Relation.TargetObject.ObjectName}.{x.Column.ColumnName}")
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (preferredNameColumns.Count > 0)
            {
                var cdCurrAccDirect = preferredNameColumns
                    .FirstOrDefault(c => c.StartsWith("cdCurrAcc.", StringComparison.OrdinalIgnoreCase));

                if (!string.IsNullOrWhiteSpace(cdCurrAccDirect))
                    return cdCurrAccDirect;

                var firstLastName = preferredNameColumns
                    .FirstOrDefault(c => c.EndsWith(".FirstLastName", StringComparison.OrdinalIgnoreCase));

                if (!string.IsNullOrWhiteSpace(firstLastName))
                    return firstLastName;

                var fullName = preferredNameColumns
                    .FirstOrDefault(c => c.EndsWith(".FullName", StringComparison.OrdinalIgnoreCase));

                if (!string.IsNullOrWhiteSpace(fullName))
                    return fullName;
            }
        }

        var baseMatches = table.Columns
            .Where(c => MatchesSemanticColumn(c, requested))
            .Select(c => c.ColumnName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (baseMatches.Count == 1)
            return baseMatches[0];

        var relationMatches = table.Relations
            .SelectMany(r => r.DisplayColumns
                .Where(c => MatchesSemanticColumn(c, requested))
                .Select(c => $"{r.TargetObject.ObjectName}.{c.ColumnName}"))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return relationMatches.Count == 1 ? relationMatches[0] : null;
    }

    private static bool MatchesSemanticColumn(NebimSchemaColumn column, string requested)
    {
        var columnName = CanonicalizeColumnIdentifier(column.ColumnName);
        if (columnName.Equals(requested, StringComparison.Ordinal))
            return true;

        if (string.IsNullOrWhiteSpace(column.BusinessName))
            return false;

        var businessName = CanonicalizeColumnIdentifier(column.BusinessName);
        return businessName.Equals(requested, StringComparison.Ordinal);
    }

    private static string CanonicalizeColumnIdentifier(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var normalized = Normalize(value);
        var compact = new string(normalized.Where(char.IsLetterOrDigit).ToArray());

        return compact
            .Replace("customer", "curracc", StringComparison.Ordinal)
            .Replace("musteri", "curracc", StringComparison.Ordinal)
            .Replace("carihesap", "curracc", StringComparison.Ordinal)
            .Replace("aciklama", "description", StringComparison.Ordinal)
            .Replace("desc", "description", StringComparison.Ordinal)
            .Replace("kodu", "code", StringComparison.Ordinal)
            .Replace("kod", "code", StringComparison.Ordinal)
            .Replace("id", "code", StringComparison.Ordinal);
    }

    /// <summary>
    /// SUM/AVG gibi sayisal aggregate'lerin gercekten olcum kolonu uzerinde kullanildigini dogrular.
    /// Model 'sum(ItemTypeCode)' gibi anlamsiz bir metrik uretirse plan reddedilip duzeltme istenir.
    /// </summary>
    private static void ValidateAggregateColumns(NebimQueryPlan plan, CandidateTable table)
    {
        foreach (var metric in plan.Metrics ?? [])
        {
            if (string.IsNullOrWhiteSpace(metric.Aggregate) || string.IsNullOrWhiteSpace(metric.Column))
                continue;

            var aggregate = metric.Aggregate.Trim();
            if (!aggregate.Equals("sum", StringComparison.OrdinalIgnoreCase)
                && !aggregate.Equals("avg", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var resolved = ResolveColumn(metric.Column, table, []);
            if (resolved.Column.IsMetricSource)
                continue;

            var metricColumns = table.Columns
                .Where(c => c.IsMetricSource)
                .Select(c => c.ColumnName)
                .ToList();

            var suggestion = metricColumns.Count == 0
                ? $"'{table.Object.ObjectName}' tablosunda toplanabilir bir ölçüm kolonu yok; ölçüm içeren bir hareket tablosu seç."
                : $"Bunun yerine şu kolonlardan birini kullan: {string.Join(", ", metricColumns)}.";

            throw new InvalidOperationException(
                $"'{resolved.Column.ColumnName}' sayısal bir ölçüm kolonu değil, {aggregate.ToUpperInvariant()} uygulanamaz. {suggestion}");
        }
    }

    /// <summary>
    /// Daha önce başarıyla çalışmış custom query kayıtlarını 'soru -> plan JSON' örnekleri olarak prompt'a ekler.
    /// Model böylece kendi doğrulanmış geçmişini taklit eder; aynı hatayı tekrarlama olasılığı düşer.
    /// Yalnızca bu isteğin aday tabloları arasında yer alan örnekler kullanılır, aksi halde model
    /// listede olmayan bir tabloyu görüp tekrar uydurabilir.
    /// </summary>
    private async Task AppendFewShotExamplesAsync(
        StringBuilder builder,
        Guid companyId,
        string message,
        IReadOnlyList<CandidateTable> candidates,
        CancellationToken cancellationToken)
    {
        List<NebimCustomQueryExecutionLog> logs;
        try
        {
            logs = (await _executionLogRepository
                    .GetSuccessfulExamplesAsync(companyId, FewShotCandidatePoolSize, cancellationToken)
                    .ConfigureAwait(false))
                .ToList();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Ornekler opsiyoneldir; alinamazsa plan uretimi sema bilgisiyle devam etmelidir.
            _logger.LogWarning(ex, "Nebim custom query few-shot örnekleri okunamadı. CompanyId={CompanyId}", companyId);
            return;
        }

        if (logs.Count == 0)
            return;

        var candidateNames = candidates
            .Select(c => c.Object.ObjectName)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var messageTokens = Normalize(message)
            .Split(TokenSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(t => t.Length >= 3)
            .ToHashSet(StringComparer.Ordinal);

        var selected = logs
            .Where(log => !string.IsNullOrWhiteSpace(log.TableName) && candidateNames.Contains(log.TableName!))
            .GroupBy(log => log.RequestText.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .Select(log => new { Log = log, Score = ScoreExample(log, messageTokens) })
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Log.CreatedDate)
            .Take(MaxFewShotExamples)
            .Select(x => x.Log)
            .ToList();

        if (selected.Count == 0)
            return;

        builder.AppendLine();
        builder.AppendLine("DOĞRULANMIŞ ÖRNEKLER (bu sistemde daha önce çalışmış ve doğru sonuç vermiş planlar):");
        builder.AppendLine("Benzer bir soru geldiğinde bu örneklerdeki tablo ve kolon tercihlerini taklit et.");

        foreach (var log in selected)
        {
            builder.AppendLine();
            builder.Append("Soru: ").AppendLine(log.RequestText.Trim());
            builder.Append("Plan: ").AppendLine(CompactJson(log.PlanJson!));
        }

        _logger.LogInformation(
            "Nebim custom query few-shot örnekleri eklendi. CompanyId={CompanyId}, Count={Count}",
            companyId,
            selected.Count);
    }

    /// <summary>
    /// Egitim dataset'indeki MSG_ prosedurlerinden soruya en yakin olanlari prompt'a ekler.
    /// Modelfile'a sadece birkac ornek gomulebildigi icin kalan havuz burada retrieval ile kullanilir.
    /// </summary>
    private async Task AppendProcedureExamplesAsync(
        StringBuilder builder,
        Guid companyId,
        string message,
        IReadOnlyList<CandidateTable> candidates,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<NebimPlannerProcedureExample> examples;
        try
        {
            var candidateNames = candidates
                .Select(c => c.Object.ObjectName)
                .ToList();

            examples = await _plannerExampleStore
                .FindSimilarAsync(companyId, message, candidateNames, MaxProcedureExamples, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Prosedur ornekleri opsiyoneldir; okunamazsa plan uretimi sema bilgisiyle devam etmelidir.
            _logger.LogWarning(ex, "Nebim planner prosedür örnekleri okunamadı. CompanyId={CompanyId}", companyId);
            return;
        }

        if (examples.Count == 0)
            return;

        builder.AppendLine();
        builder.AppendLine("BENZER NEBIM PROSEDÜRLERİ (bu sistemde üretimde kullanılan gerçek SQL'ler):");
        builder.AppendLine("Bu prosedürlerdeki tablo, join ve kolon tercihlerini referans al. SQL'i kopyalama, plan JSON üret.");

        foreach (var example in examples)
        {
            builder.AppendLine();
            builder.Append("Prosedür: ").AppendLine(example.ProcedureName);
            builder.Append("SQL: ").AppendLine(TrimToLength(example.ProcedureSql, MaxProcedureExampleChars));
        }

        _logger.LogInformation(
            "Nebim planner prosedür örnekleri eklendi. CompanyId={CompanyId}, Count={Count}",
            companyId,
            examples.Count);
    }

    /// <summary>
    /// Uzun prosedur metinlerini prompt butcesine sigacak sekilde kisaltir.
    /// </summary>
    private static string TrimToLength(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength] + " ...";

    /// <summary>
    /// Ornegi kullanicinin sorusuyla kelime ortakligina gore puanlar; en benzer ornekler one alinir.
    /// </summary>
    private static int ScoreExample(NebimCustomQueryExecutionLog log, IReadOnlyCollection<string> messageTokens)
    {
        if (messageTokens.Count == 0)
            return 0;

        var exampleTokens = Normalize(log.RequestText)
            .Split(TokenSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(t => t.Length >= 3)
            .ToHashSet(StringComparer.Ordinal);

        return exampleTokens.Count(messageTokens.Contains);
    }

    /// <summary>
    /// Plan JSON'unu tek satira indirger; prompt'ta gereksiz token harcanmasini onler.
    /// </summary>
    private static string CompactJson(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return JsonSerializer.Serialize(document.RootElement);
        }
        catch (JsonException)
        {
            return json.Replace("\r", string.Empty).Replace("\n", " ");
        }
    }

    private static List<string>? FilterKnown(List<string>? values, HashSet<string> allowed)
    {
        if (values is not { Count: > 0 })
            return values;

        return values
            .Where(v => !string.IsNullOrWhiteSpace(v) && allowed.Contains(v.Trim()))
            .Select(v => v.Trim())
            .ToList();
    }

    /// <summary>
    /// Modelin atlad\u0131\u011f\u0131 \u00e7ekirdek kolonlar\u0131 plana ekler. B\u00f6ylece sipari\u015f/fatura raporlar\u0131nda
    /// OrderNumber, OrderDate, CurrAccDescription gibi kolonlar\u0131n d\u00fc\u015fmesi engellenir.
    /// </summary>
    private static void EnrichPlanWithCoreColumns(NebimQueryPlan plan, CandidateTable table)
    {
        // Aggregate planlarda \u00e7ekirdek kolon eklemek GROUP BY setini bozar ve her sat\u0131r\u0131 tekil gruba
        // d\u00f6n\u00fc\u015ft\u00fcr\u00fcr. Bu nedenle metrik varken se\u00e7im sadece groupBy kolonlar\u0131 ile s\u0131n\u0131rlan\u0131r.
        if (plan.Metrics is { Count: > 0 })
        {
            plan.Columns = (plan.GroupBy ?? []).ToList();
            return;
        }

        if (table.CoreColumns.Count == 0)
            return;

        var columns = plan.Columns is null ? [] : plan.Columns.ToList();
        var existing = new HashSet<string>(columns, StringComparer.OrdinalIgnoreCase);

        foreach (var core in table.CoreColumns)
        {
            if (columns.Count >= MaxPlanColumns)
                break;

            if (existing.Add(core.ColumnName))
                columns.Add(core.ColumnName);
        }

        plan.Columns = columns;
    }

    private static (string Sql, DynamicParameters Parameters) BuildSql(NebimQueryPlan plan, CandidateTable table)
    {
        var parameters = new DynamicParameters();
        var limit = plan.Limit is > 0 ? Math.Min(plan.Limit.Value, MaxLimit) : DefaultLimit;
        parameters.Add("limit", limit);

        // Plan içinde gerçekten kullanılan ilişkiler; yalnızca bunlar için JOIN üretilir.
        var usedRelations = new List<CandidateRelation>();

        ResolvedColumn Resolve(string? columnName) => ResolveColumn(columnName, table, usedRelations);

        var metrics = plan.Metrics ?? [];
        var groupBy = (plan.GroupBy ?? []).Select(Resolve).ToList();
        var columns = (plan.Columns ?? []).Select(Resolve).ToList();

        var selectParts = new List<string>();
        var aliasSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (metrics.Count > 0)
        {
            if (groupBy.Count == 0)
                groupBy = columns.ToList();

            foreach (var column in columns.Where(c => !groupBy.Any(g => g.Key.Equals(c.Key, StringComparison.OrdinalIgnoreCase))))
                groupBy.Add(column);

            selectParts.AddRange(groupBy.Select(c => $"{Bracket(c.OutputAlias)} = {c.Sql}"));

            foreach (var metric in metrics)
            {
                var metricColumn = Resolve(metric.Column);
                if (!AllowedAggregates.TryGetValue(metric.Aggregate ?? string.Empty, out var aggregate))
                    throw new InvalidOperationException($"Desteklenmeyen aggregate: {metric.Aggregate}");

                var alias = SanitizeAlias(metric.Alias, $"{metric.Aggregate}_{metricColumn.Column.ColumnName}");
                if (!aliasSet.Add(alias))
                    alias = $"{alias}_{aliasSet.Count}";

                var expression = aggregate == "COUNT_DISTINCT"
                    ? $"COUNT(DISTINCT {metricColumn.Sql})"
                    : $"{aggregate}({metricColumn.Sql})";

                selectParts.Add($"{Bracket(alias)} = {expression}");
            }
        }
        else
        {
            var selectColumns = columns.Count > 0
                ? columns
                : table.PromptColumns.Take(15).Select(c => new ResolvedColumn(c, BaseTableAlias, null)).ToList();

            selectParts.AddRange(selectColumns.Select(c => $"{Bracket(c.OutputAlias)} = {c.Sql}"));
        }

        if (selectParts.Count == 0)
            throw new InvalidOperationException("Sorgu planında seçilecek kolon bulunamadı.");

        var whereParts = new List<string>();
        var hasDateFilter = false;
        var parameterIndex = 0;

        foreach (var filter in plan.Filters ?? [])
        {
            var column = Resolve(filter.Column);
            filter.Operator = NormalizeOperator(filter.Operator);

            if (!AllowedOperators.Contains(filter.Operator))
                throw new InvalidOperationException($"Desteklenmeyen operatör: {filter.Operator}");

            if (column.Column.IsDateField)
                hasDateFilter = true;

            whereParts.Add(BuildFilterExpression(filter, column, parameters, ref parameterIndex));
        }

        if (ShouldApplyDefaultDateFilter(plan, table, hasDateFilter, usedRelations))
        {
            var defaultDateColumn = ResolveDefaultDateColumn(table);
            if (defaultDateColumn is not null)
            {
                parameters.Add("defaultStartDate", DateTime.Today.AddDays(-DefaultDateRangeDays));
                whereParts.Add($"{Bracket(BaseTableAlias)}.{Bracket(defaultDateColumn.ColumnName)} >= @defaultStartDate");
            }
        }

        var sql = new StringBuilder();
        sql.Append("SELECT TOP (@limit) ").AppendLine(string.Join(", ", selectParts));
        sql.Append("FROM ").Append(Bracket(table.Object.SchemaName)).Append('.').Append(Bracket(table.Object.ObjectName))
           .Append(" AS ").Append(Bracket(BaseTableAlias)).AppendLine(" WITH (NOLOCK)");

        AppendJoinClauses(sql, usedRelations);

        if (whereParts.Count > 0)
            sql.Append("WHERE ").AppendLine(string.Join(" AND ", whereParts));

        if (metrics.Count > 0 && groupBy.Count > 0)
            sql.Append("GROUP BY ").AppendLine(string.Join(", ", groupBy.Select(c => c.Sql)));

        var orderParts = BuildOrderBy(plan, table, aliasSet, groupBy, metrics.Count > 0, usedRelations);
        if (orderParts.Count > 0)
            sql.Append("ORDER BY ").AppendLine(string.Join(", ", orderParts));

        return (sql.ToString(), parameters);
    }

    private static string NormalizeOperator(string? operatorName)
    {
        if (string.IsNullOrWhiteSpace(operatorName))
            return string.Empty;

        var trimmed = operatorName.Trim();
        return OperatorAliases.TryGetValue(trimmed, out var canonical)
            ? canonical
            : trimmed.ToLowerInvariant();
    }

    private static void AppendJoinClauses(StringBuilder sql, IEnumerable<CandidateRelation> usedRelations)
    {
        var emittedAliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var relation in usedRelations)
        {
            for (var i = 0; i < relation.Path.Count; i++)
            {
                var step = relation.Path[i];
                if (!emittedAliases.Add(step.Alias))
                    continue;

                var sourceAlias = i == 0
                    ? BaseTableAlias
                    : relation.Path[i - 1].Alias;

                sql.Append("LEFT JOIN ")
                    .Append(Bracket(step.Relation.TargetSchemaName))
                    .Append('.')
                    .Append(Bracket(step.Relation.TargetObjectName))
                    .Append(" AS ")
                    .Append(Bracket(step.Alias))
                    .Append(" WITH (NOLOCK) ON ")
                    .Append(Bracket(step.Alias))
                    .Append('.')
                    .Append(Bracket(step.Relation.TargetColumnName))
                    .Append(" = ")
                    .Append(Bracket(sourceAlias))
                    .Append('.')
                    .AppendLine(Bracket(step.Relation.SourceColumnName));
            }
        }
    }

    private static string DescribeRelationPath(string baseTableName, CandidateRelation relation)
    {
        var current = baseTableName;
        var parts = new List<string>();

        foreach (var step in relation.Path)
        {
            parts.Add($"{current}.{step.Relation.SourceColumnName} = {step.Relation.TargetObjectName}.{step.Relation.TargetColumnName}");
            current = step.Relation.TargetObjectName;
        }

        return string.Join(" -> ", parts);
    }

    private static List<string> BuildOrderBy(
        NebimQueryPlan plan,
        CandidateTable table,
        IReadOnlyCollection<string> aliases,
        IReadOnlyCollection<ResolvedColumn> groupBy,
        bool isAggregated,
        List<CandidateRelation> usedRelations)
    {
        var orderParts = new List<string>();

        foreach (var sort in plan.Sort ?? [])
        {
            if (string.IsNullOrWhiteSpace(sort.Column))
                continue;

            var direction = string.Equals(sort.Direction, "asc", StringComparison.OrdinalIgnoreCase) ? "ASC" : "DESC";

            if (aliases.Contains(sort.Column))
            {
                orderParts.Add($"{Bracket(sort.Column)} {direction}");
                continue;
            }

            var column = ResolveColumn(sort.Column, table, usedRelations);
            if (isAggregated && !groupBy.Any(g => g.Key.Equals(column.Key, StringComparison.OrdinalIgnoreCase)))
                continue;

            orderParts.Add($"{column.Sql} {direction}");
        }

        return orderParts;
    }

    private static string BuildFilterExpression(
        NebimQueryPlanFilter filter,
        ResolvedColumn resolved,
        DynamicParameters parameters,
        ref int parameterIndex)
    {
        var column = resolved.Column;
        var columnSql = resolved.Sql;

        if (string.Equals(filter.Operator, "between", StringComparison.OrdinalIgnoreCase))
        {
            var startName = $"p{parameterIndex++}";
            var endName = $"p{parameterIndex++}";
            parameters.Add(startName, ConvertValue(filter.Value, column));
            parameters.Add(endName, ConvertEndValue(filter.Value2, column));

            return column.IsDateField
                ? $"({columnSql} >= @{startName} AND {columnSql} < @{endName})"
                : $"({columnSql} BETWEEN @{startName} AND @{endName})";
        }

        var name = $"p{parameterIndex++}";

        switch (filter.Operator?.ToLowerInvariant())
        {
            case "ne":
                parameters.Add(name, ConvertValue(filter.Value, column));
                return $"{columnSql} <> @{name}";
            case "gt":
                parameters.Add(name, ConvertValue(filter.Value, column));
                return $"{columnSql} > @{name}";
            case "gte":
                parameters.Add(name, ConvertValue(filter.Value, column));
                return $"{columnSql} >= @{name}";
            case "lt":
                parameters.Add(name, ConvertValue(filter.Value, column));
                return $"{columnSql} < @{name}";
            case "lte":
                parameters.Add(name, ConvertValue(filter.Value, column));
                return $"{columnSql} <= @{name}";
            case "contains":
                parameters.Add(name, $"%{filter.Value}%");
                return $"{columnSql} LIKE @{name}";
            case "startswith":
                parameters.Add(name, $"{filter.Value}%");
                return $"{columnSql} LIKE @{name}";
            default:
                parameters.Add(name, ConvertValue(filter.Value, column));
                return $"{columnSql} = @{name}";
        }
    }

    private static object? ConvertValue(string? value, NebimSchemaColumn column)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        if (column.IsDateField && DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return date.Date;

        if (column.IsMetricSource && decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var number))
            return number;

        return value;
    }

    /// <summary>
    /// Tarih aralığının bitişini index dostu şekilde ertesi günün başlangıcına çevirir.
    /// </summary>
    private static object? ConvertEndValue(string? value, NebimSchemaColumn column)
    {
        if (column.IsDateField && DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return date.Date.AddDays(1);

        return ConvertValue(value, column);
    }

    private static bool ShouldApplyDefaultDateFilter(
        NebimQueryPlan plan,
        CandidateTable table,
        bool hasDateFilter,
        List<CandidateRelation> usedRelations)
    {
        if (hasDateFilter)
            return false;

        // "en son" gibi sorularda tarih sıralaması semantiği belirler; varsayılan tarih filtresi
        // bu anlamı bozup yanlışlıkla 0 satıra düşürebilir.
        foreach (var sort in plan.Sort ?? [])
        {
            if (string.IsNullOrWhiteSpace(sort.Column))
                continue;

            try
            {
                var resolved = ResolveColumn(sort.Column, table, usedRelations);
                if (resolved.Column.IsDateField)
                    return false;
            }
            catch (InvalidOperationException)
            {
                // Geçersiz sort kolonu sonrasında sanitize aşamasında elenir.
            }
        }

        // Varsayılan tarih filtresi yalnızca aggregate raporlarda koruma amaçlı uygulanır.
        return plan.Metrics is { Count: > 0 };
    }

    private static NebimSchemaColumn? ResolveDefaultDateColumn(CandidateTable table)
    {
        foreach (var preferred in PreferredDateColumns)
        {
            var match = table.Columns.FirstOrDefault(c =>
                IsBusinessDateColumn(c) && c.ColumnName.Equals(preferred, StringComparison.OrdinalIgnoreCase));

            if (match is not null)
                return match;
        }

        var businessDate = table.Columns.FirstOrDefault(IsBusinessDateColumn);
        if (businessDate is not null)
            return businessDate;

        return table.Columns.FirstOrDefault(c => c.IsDateField);
    }

    /// <summary>
    /// Plan içindeki kolon adını çözer. 'HedefTablo.Kolon' biçimindeki adlar izinli ilişkiler üzerinden
    /// JOIN'e dönüştürülür ve kullanılan ilişki <paramref name="usedRelations"/> listesine eklenir.
    /// </summary>
    private static ResolvedColumn ResolveColumn(string? columnName, CandidateTable table, List<CandidateRelation> usedRelations)
    {
        if (string.IsNullOrWhiteSpace(columnName))
            throw new InvalidOperationException("Sorgu planında kolon adı boş.");

        var trimmed = columnName.Trim();
        var separatorIndex = trimmed.IndexOf('.', StringComparison.Ordinal);

        if (separatorIndex > 0)
        {
            var targetName = trimmed[..separatorIndex].Trim();
            var targetColumnName = trimmed[(separatorIndex + 1)..].Trim();

            // Model ana tabloyu da niteleyerek yazmış olabilir.
            if (targetName.Equals(table.Object.ObjectName, StringComparison.OrdinalIgnoreCase))
                return ResolveBaseColumn(targetColumnName, table);

            var relation = table.Relations.FirstOrDefault(r =>
                r.TargetObject.ObjectName.Equals(targetName, StringComparison.OrdinalIgnoreCase))
                ?? table.Relations.FirstOrDefault(r =>
                    MatchesRelationName(r, targetName));

            if (relation is null)
            {
                var allowed = table.Relations.Count == 0
                    ? "yok"
                    : string.Join(", ", table.Relations.Select(r => r.TargetObject.ObjectName));

                throw new InvalidOperationException($"İzinli olmayan ilişki: {trimmed}. Kullanılabilir ilişkili tablolar: {allowed}");
            }

            var relationColumn = relation.DisplayColumns.FirstOrDefault(c =>
                c.ColumnName.Equals(targetColumnName, StringComparison.OrdinalIgnoreCase));

            if (relationColumn is null)
            {
                var allowedColumns = string.Join(", ", relation.DisplayColumns.Select(c => c.ColumnName));
                throw new InvalidOperationException(
                    $"İzinli olmayan kolon: {trimmed}. {relation.TargetObject.ObjectName} için kullanılabilir kolonlar: {allowedColumns}");
            }

            if (!usedRelations.Contains(relation))
                usedRelations.Add(relation);

            return new ResolvedColumn(relationColumn, relation.Path[^1].Alias, relation);
        }

        return ResolveBaseColumn(trimmed, table);
    }

    /// <summary>
    /// Model ilişkili tabloyu 'trOrderHeader' yerine 'OrderHeader' gibi ön eksiz yazabiliyor.
    /// Bu durumda da doğru ilişkiyi eşleştirir.
    /// </summary>
    private static bool MatchesRelationName(CandidateRelation relation, string targetName)
    {
        var objectName = relation.TargetObject.ObjectName;

        if (objectName.EndsWith(targetName, StringComparison.OrdinalIgnoreCase))
            return true;

        return !string.IsNullOrWhiteSpace(relation.TargetObject.BusinessName)
            && relation.TargetObject.BusinessName.Equals(targetName, StringComparison.OrdinalIgnoreCase);
    }

    private static ResolvedColumn ResolveBaseColumn(string columnName, CandidateTable table)
    {
        var column = table.Columns.FirstOrDefault(c =>
            c.ColumnName.Equals(columnName, StringComparison.OrdinalIgnoreCase));

        return column is null
            ? throw new InvalidOperationException($"İzinli olmayan kolon: {columnName}")
            : new ResolvedColumn(column, BaseTableAlias, null);
    }

    private static string SanitizeAlias(string? alias, string fallback)
    {
        var source = string.IsNullOrWhiteSpace(alias) ? fallback : alias;
        var sanitized = new string(source.Where(char.IsLetterOrDigit).ToArray());

        return string.IsNullOrWhiteSpace(sanitized) ? "Value" : sanitized;
    }

    private static string Bracket(string identifier)
    {
        if (identifier.Contains(']', StringComparison.Ordinal) || identifier.Contains('[', StringComparison.Ordinal))
            throw new InvalidOperationException($"Geçersiz tanımlayıcı: {identifier}");

        return $"[{identifier}]";
    }

    /// <param name="Columns">Tablonun izinli tüm kolonları. Plan doğrulaması bu küme üzerinden yapılır.</param>
    /// <param name="PromptColumns">Modele gönderilen kısaltılmış kolon listesi.</param>
    /// <param name="CoreColumns">Raporda her zaman bulunması gereken çekirdek kolonlar (CoreOrder sırasıyla).</param>
    /// <param name="Relations">Bu tablodan kurulabilecek izinli JOIN ilişkileri.</param>
    private sealed record CandidateTable(
        NebimSchemaObject Object,
        List<NebimSchemaColumn> Columns,
        List<NebimSchemaColumn> PromptColumns,
        List<NebimSchemaColumn> CoreColumns,
        List<CandidateRelation> Relations);

    /// <param name="Path">Ana tablodan hedef tabloya kadar izinli JOIN adımları.</param>
    /// <param name="DisplayColumns">Modele sunulan ve JOIN üzerinden seçilebilecek hedef kolonlar.</param>
    private sealed record CandidateRelation(
        NebimSchemaObject TargetObject,
        List<RelationPathStep> Path,
        List<NebimSchemaColumn> DisplayColumns);

    private sealed record RelationPathStep(
        NebimSchemaRelation Relation,
        string Alias);

    /// <summary>
    /// Bir aday tablodan baslatilabilen, yonu normalize edilmis iliski.
    /// </summary>
    /// <param name="OwnerObjectId">JOIN'i baslatan aday tablonun Id'si.</param>
    private sealed record DirectedRelation(
        Guid OwnerObjectId,
        Guid TargetObjectId,
        NebimSchemaRelation Relation);

    /// <summary>
    /// Plan kolonunun SQL karşılığı. Ana tablo için <c>t0</c>, JOIN'ler için ilişki takma adı kullanılır.
    /// </summary>
    private sealed record ResolvedColumn(
        NebimSchemaColumn Column,
        string TableAlias,
        CandidateRelation? Relation)
    {
        /// <summary>Plan içindeki benzersiz kolon anahtarı (gerekirse tablo nitelikli).</summary>
        public string Key => Relation is null
            ? Column.ColumnName
            : $"{Relation.TargetObject.ObjectName}.{Column.ColumnName}";

        /// <summary>Sonuç setindeki kolon adı. JOIN kolonlarında ad çakışmasını önler.</summary>
        public string OutputAlias => Relation is null
            ? Column.ColumnName
            : $"{Relation.TargetObject.ObjectName}_{Column.ColumnName}";

        public string Sql => $"{Bracket(TableAlias)}.{Bracket(Column.ColumnName)}";
    }
}
