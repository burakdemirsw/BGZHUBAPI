using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Nebim;
using Application.Repositories;
using Application.Services.Nebim;
using Dapper;
using Domain.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.Nebim;

/// <summary>
/// Nebim şema metadatasını (tablo/view + kolon + Türkçe kolon açıklaması) kendi veritabanımıza işler.
/// </summary>
public sealed class NebimSchemaSyncService : INebimSchemaSyncService
{
    private const int DefaultTop = 50;
    private const int MaxTop = 500;
    private const int CommandTimeoutSeconds = 120;

    private const int MinCategoryTokenLength = 2;

    private const string MostUsedObjectsSql = @"
SELECT TOP (@top)
    ReferencedSchema = ref.[schema_name],
    ref.ObjectName,
    ref.ObjectType,
    ProcedureCount = COUNT(DISTINCT ref.ProcName)
FROM (
    SELECT
        ProcName       = p.name,
        [schema_name]  = COALESCE(sed.referenced_schema_name, 'dbo'),
        ObjectName     = sed.referenced_entity_name,
        ObjectType     = o.type_desc
    FROM sys.sql_expression_dependencies sed
    JOIN sys.procedures p
        ON p.object_id = sed.referencing_id
    LEFT JOIN sys.objects o
        ON o.object_id = sed.referenced_id
    WHERE p.name LIKE 'MSG[_]%'
      AND (o.type IN ('U') OR o.object_id IS NULL)
      AND o.type_desc IS NOT NULL
      AND sed.referenced_entity_name NOT LIKE '%zt%'
) AS ref
GROUP BY ref.[schema_name], ref.ObjectName, ref.ObjectType
ORDER BY ProcedureCount DESC, ref.ObjectName;";

    private const string SpecificObjectsSql = @"
SELECT
    ReferencedSchema = s.name,
    o.name AS ObjectName,
    o.type_desc AS ObjectType,
    ProcedureCount = ISNULL(dep.ProcedureCount, 0)
FROM sys.objects o
JOIN sys.schemas s ON s.schema_id = o.schema_id
LEFT JOIN (
    SELECT
        ReferencedSchema = COALESCE(sed.referenced_schema_name, s2.name, 'dbo'),
        ObjectName = sed.referenced_entity_name,
        ProcedureCount = COUNT(DISTINCT p.name)
    FROM sys.sql_expression_dependencies sed
    JOIN sys.procedures p ON p.object_id = sed.referencing_id
    LEFT JOIN sys.objects o2 ON o2.object_id = sed.referenced_id
    LEFT JOIN sys.schemas s2 ON s2.schema_id = o2.schema_id
    WHERE p.name LIKE 'MSG[_]%'
    GROUP BY COALESCE(sed.referenced_schema_name, s2.name, 'dbo'), sed.referenced_entity_name
) dep ON dep.ReferencedSchema = s.name AND dep.ObjectName = o.name
WHERE o.type IN ('U','V')
  AND o.name IN @objectNames
ORDER BY o.name;";

    private const string ColumnsSql = @"
SELECT
    SchemaName = s.name,
    ObjectName = o.name,
    ColumnName = c.name,
    DataType   = t.name,
    MaxLength  = c.max_length,
    Precision  = c.precision,
    Scale      = c.scale,
    IsNullable = c.is_nullable,
    ColumnOrder = c.column_id
FROM sys.columns c
JOIN sys.objects o ON o.object_id = c.object_id
JOIN sys.schemas s ON s.schema_id = o.schema_id
JOIN sys.types t ON t.user_type_id = c.user_type_id
WHERE o.type IN ('U','V')
  AND o.name IN @objectNames
ORDER BY s.name, o.name, c.column_id;";

    private const string ForeignKeysSql = @"
SELECT
    ConstraintName   = fk.name,
    SourceSchemaName = ss.name,
    SourceObjectName = so.name,
    SourceColumnName = sc.name,
    TargetSchemaName = ts.name,
    TargetObjectName = tobj.name,
    TargetColumnName = tc.name
FROM sys.foreign_keys fk
JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id = fk.object_id
JOIN sys.objects  so   ON so.object_id  = fk.parent_object_id
JOIN sys.schemas  ss   ON ss.schema_id  = so.schema_id
JOIN sys.columns  sc   ON sc.object_id  = fkc.parent_object_id  AND sc.column_id = fkc.parent_column_id
JOIN sys.objects  tobj ON tobj.object_id = fk.referenced_object_id
JOIN sys.schemas  ts   ON ts.schema_id  = tobj.schema_id
JOIN sys.columns  tc   ON tc.object_id  = fkc.referenced_object_id AND tc.column_id = fkc.referenced_column_id
WHERE so.name IN @objectNames
ORDER BY so.name, fk.name;";

    private const string FieldDescriptionsSql = @"
SELECT
    Field,
    Description
FROM NebimV3Master..bsField
WHERE LangCode = 'TR';";

    private static readonly HashSet<string> DateTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "date", "datetime", "datetime2", "smalldatetime", "datetimeoffset"
    };

    private static readonly HashSet<string> NumericTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "decimal", "numeric", "money", "smallmoney", "float", "real", "int", "bigint", "smallint", "tinyint"
    };

    private static readonly HashSet<string> TextTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "char", "nchar", "varchar", "nvarchar"
    };

    private static readonly SchemaCategorySeed[] SchemaCategorySeeds =
    [
        new("Stok", "Stok, depo ve envanter hareketleri.", "stok,stock,inventory,depo,warehouse,envanter", ["stok", "stock", "inventory", "depo", "warehouse", "envanter"]),
        new("Sipariş", "Sipariş başlık/satır ve sipariş süreçleri.", "siparis,sipariş,order,satis,satış", ["siparis", "order", "satis", "salesorder", "orderline"]),
        new("Fatura", "Fatura ve faturalama süreçleri.", "fatura,invoice,einvoice,irsaliye", ["fatura", "invoice", "einvoice", "irsaliye"]),
        new("Ürün", "Ürün, kart ve ürün açıklama verileri.", "urun,ürün,item,product,malzeme", ["urun", "item", "product", "malzeme"]),
        new("Barkod", "Barkod ve etiket verileri.", "barkod,barcode,etiket,label", ["barkod", "barcode", "etiket", "label"])
    ];

    private readonly INebimConnectionResolver _connectionResolver;
    private readonly INebimSchemaObjectRepository _schemaObjectRepository;
    private readonly INebimSchemaCategoryRepository _schemaCategoryRepository;
    private readonly INebimSchemaCategoryMapRepository _schemaCategoryMapRepository;
    private readonly INebimSchemaColumnRepository _schemaColumnRepository;
    private readonly INebimSchemaRelationRepository _schemaRelationRepository;
    private readonly INebimSchemaSemanticService _semanticService;
    private readonly ILogger<NebimSchemaSyncService> _logger;

    public NebimSchemaSyncService(
        INebimConnectionResolver connectionResolver,
        INebimSchemaObjectRepository schemaObjectRepository,
        INebimSchemaCategoryRepository schemaCategoryRepository,
        INebimSchemaCategoryMapRepository schemaCategoryMapRepository,
        INebimSchemaColumnRepository schemaColumnRepository,
        INebimSchemaRelationRepository schemaRelationRepository,
        INebimSchemaSemanticService semanticService,
        ILogger<NebimSchemaSyncService> logger)
    {
        ArgumentNullException.ThrowIfNull(connectionResolver);
        ArgumentNullException.ThrowIfNull(schemaObjectRepository);
        ArgumentNullException.ThrowIfNull(schemaCategoryRepository);
        ArgumentNullException.ThrowIfNull(schemaCategoryMapRepository);
        ArgumentNullException.ThrowIfNull(schemaColumnRepository);
        ArgumentNullException.ThrowIfNull(schemaRelationRepository);
        ArgumentNullException.ThrowIfNull(semanticService);
        ArgumentNullException.ThrowIfNull(logger);

        _connectionResolver = connectionResolver;
        _schemaObjectRepository = schemaObjectRepository;
        _schemaCategoryRepository = schemaCategoryRepository;
        _schemaCategoryMapRepository = schemaCategoryMapRepository;
        _schemaColumnRepository = schemaColumnRepository;
        _schemaRelationRepository = schemaRelationRepository;
        _semanticService = semanticService;
        _logger = logger;
    }

    public async Task<NebimSchemaSyncResponse> SyncMostUsedObjectsAsync(Guid companyId, int top, CancellationToken cancellationToken = default)
    {
        if (companyId == Guid.Empty)
            throw new ArgumentException("CompanyId boş olamaz.", nameof(companyId));

        var effectiveTop = top <= 0 ? DefaultTop : Math.Min(top, MaxTop);
        var connectionString = await _connectionResolver.ResolveAsync(companyId, cancellationToken).ConfigureAwait(false);

        var sourceObjects = await ReadMostUsedObjectsAsync(connectionString, effectiveTop, cancellationToken).ConfigureAwait(false);
        return await SyncSourceObjectsAsync(companyId, effectiveTop, connectionString, sourceObjects, cancellationToken).ConfigureAwait(false);
    }

    public async Task<NebimSchemaSyncResponse> SyncObjectsByNameAsync(
        Guid companyId,
        IReadOnlyCollection<string> objectNames,
        CancellationToken cancellationToken = default)
    {
        if (companyId == Guid.Empty)
            throw new ArgumentException("CompanyId boş olamaz.", nameof(companyId));

        ArgumentNullException.ThrowIfNull(objectNames);

        var normalizedObjectNames = objectNames
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (normalizedObjectNames.Count == 0)
            return new NebimSchemaSyncResponse(companyId, 0, 0, 0, 0, DateTime.UtcNow, []);

        var connectionString = await _connectionResolver.ResolveAsync(companyId, cancellationToken).ConfigureAwait(false);
        var sourceObjects = await ReadSpecificObjectsAsync(connectionString, normalizedObjectNames, cancellationToken).ConfigureAwait(false);

        return await SyncSourceObjectsAsync(
            companyId,
            normalizedObjectNames.Count,
            connectionString,
            sourceObjects,
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<NebimSchemaSyncResponse> SyncSourceObjectsAsync(
        Guid companyId,
        int requestedTop,
        string connectionString,
        List<NebimSourceObjectRow> sourceObjects,
        CancellationToken cancellationToken)
    {
        if (sourceObjects.Count == 0)
        {
            return new NebimSchemaSyncResponse(companyId, requestedTop, 0, 0, 0, DateTime.UtcNow, []);
        }

        var objectNames = sourceObjects.Select(x => x.ObjectName).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var sourceColumns = await ReadColumnsAsync(connectionString, objectNames, cancellationToken).ConfigureAwait(false);
        var fieldDescriptions = await ReadFieldDescriptionsAsync(connectionString, cancellationToken).ConfigureAwait(false);

        var syncedAt = DateTime.UtcNow;
        var results = new List<NebimSchemaSyncObjectResult>(sourceObjects.Count);
        var totalColumns = 0;
        var totalDescribed = 0;

        var existingObjects = await _schemaObjectRepository
            .GetWhere(x => x.CompanyId == companyId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var existingObjectMap = existingObjects.ToDictionary(
            x => BuildObjectKey(x.SchemaName, x.ObjectName),
            StringComparer.OrdinalIgnoreCase);

        var existingColumns = await _schemaColumnRepository
            .GetWhere(x => x.CompanyId == companyId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var newObjects = new List<NebimSchemaObject>();
        var newColumns = new List<NebimSchemaColumn>();

        foreach (var source in sourceObjects)
        {
            var key = BuildObjectKey(source.ReferencedSchema, source.ObjectName);
            if (!existingObjectMap.TryGetValue(key, out var schemaObject))
            {
                schemaObject = new NebimSchemaObject
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId,
                    SchemaName = source.ReferencedSchema ?? "dbo",
                    ObjectName = source.ObjectName,
                    CreatedDate = syncedAt,
                    IsAllowed = true
                };

                existingObjectMap[key] = schemaObject;
                newObjects.Add(schemaObject);
            }

            schemaObject.ObjectType = source.ObjectType ?? "UNKNOWN";
            schemaObject.ProcedureCount = source.ProcedureCount;
            schemaObject.Domain ??= await _semanticService
                .InferDomainAsync(companyId, schemaObject.ObjectName, cancellationToken)
                .ConfigureAwait(false);
            schemaObject.LastSyncedAt = syncedAt;
            schemaObject.UpdatedDate = syncedAt;

            var objectColumns = sourceColumns
                .Where(c => string.Equals(c.ObjectName, source.ObjectName, StringComparison.OrdinalIgnoreCase)
                         && string.Equals(c.SchemaName, source.ReferencedSchema, StringComparison.OrdinalIgnoreCase))
                .ToList();

            var describedCount = 0;

            foreach (var sourceColumn in objectColumns)
            {
                var column = existingColumns.FirstOrDefault(x =>
                    x.SchemaObjectId == schemaObject.Id &&
                    string.Equals(x.ColumnName, sourceColumn.ColumnName, StringComparison.OrdinalIgnoreCase));

                if (column is null)
                {
                    column = new NebimSchemaColumn
                    {
                        Id = Guid.NewGuid(),
                        CompanyId = companyId,
                        SchemaObjectId = schemaObject.Id,
                        ColumnName = sourceColumn.ColumnName,
                        CreatedDate = syncedAt,
                        IsAllowed = true
                    };

                    existingColumns.Add(column);
                    newColumns.Add(column);
                }

                column.DataType = sourceColumn.DataType;
                column.MaxLength = sourceColumn.MaxLength;
                column.Precision = sourceColumn.Precision;
                column.Scale = sourceColumn.Scale;
                column.IsNullable = sourceColumn.IsNullable;
                column.ColumnOrder = sourceColumn.ColumnOrder;
                column.IsDateField = DateTypes.Contains(sourceColumn.DataType);
                column.IsFilterable = column.IsDateField
                    || TextTypes.Contains(sourceColumn.DataType)
                    || NumericTypes.Contains(sourceColumn.DataType);
                column.IsSortable = column.IsFilterable;
                column.IsGroupable = column.IsDateField || TextTypes.Contains(sourceColumn.DataType);
                column.IsMetricSource = NumericTypes.Contains(sourceColumn.DataType) && !column.IsDateField;

                var coreOrder = await _semanticService
                    .GetCoreOrderAsync(companyId, schemaObject.Domain, sourceColumn.ColumnName, cancellationToken)
                    .ConfigureAwait(false);
                column.IsCoreColumn = coreOrder.HasValue;
                column.CoreOrder = coreOrder ?? 0;

                column.LastSyncedAt = syncedAt;
                column.UpdatedDate = syncedAt;

                if (fieldDescriptions.TryGetValue(sourceColumn.ColumnName, out var description))
                {
                    column.BusinessName = description;
                    describedCount++;
                }
            }

            totalColumns += objectColumns.Count;
            totalDescribed += describedCount;

            results.Add(new NebimSchemaSyncObjectResult(
                schemaObject.SchemaName,
                schemaObject.ObjectName,
                schemaObject.ObjectType,
                schemaObject.ProcedureCount,
                objectColumns.Count,
                describedCount));
        }

        if (newObjects.Count > 0)
            await _schemaObjectRepository.AddRangeAsync(newObjects).ConfigureAwait(false);

        if (newColumns.Count > 0)
            await _schemaColumnRepository.AddRangeAsync(newColumns).ConfigureAwait(false);

        await _schemaObjectRepository.SaveChangesAsync().ConfigureAwait(false);

        await SyncSchemaCategoriesAsync(companyId, existingObjectMap.Values, syncedAt, cancellationToken).ConfigureAwait(false);

        var relationCount = await SyncRelationsAsync(
            companyId,
            connectionString,
            objectNames,
            existingObjectMap,
            syncedAt,
            cancellationToken).ConfigureAwait(false);

        _logger.LogInformation(
            "Nebim şema senkronizasyonu tamamlandı. CompanyId={CompanyId}, Objects={ObjectCount}, Columns={ColumnCount}, Relations={RelationCount}",
            companyId,
            results.Count,
            totalColumns,
            relationCount);

        return new NebimSchemaSyncResponse(
            companyId,
            requestedTop,
            results.Count,
            totalColumns,
            totalDescribed,
            syncedAt,
            results);
    }

    /// <summary>
    /// Şema objelerini ön tanımlı iş kategorileriyle eşler ve kategori sözlüğünü güncel tutar.
    /// </summary>
    private async Task SyncSchemaCategoriesAsync(
        Guid companyId,
        IEnumerable<NebimSchemaObject> schemaObjects,
        DateTime syncedAt,
        CancellationToken cancellationToken)
    {
        var objects = schemaObjects
            .Where(x => x.CompanyId == companyId)
            .ToList();

        if (objects.Count == 0)
            return;

        var categories = await _schemaCategoryRepository
            .GetAll()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var categoryByName = categories.ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);
        var newCategories = new List<NebimSchemaCategory>();

        foreach (var seed in SchemaCategorySeeds)
        {
            if (categoryByName.TryGetValue(seed.Name, out var existing))
            {
                existing.Description = seed.Description;
                existing.Keywords = seed.Keywords;
                existing.IsActive = true;
                existing.UpdatedDate = syncedAt;
                continue;
            }

            var category = new NebimSchemaCategory
            {
                Id = Guid.NewGuid(),
                Name = seed.Name,
                Description = seed.Description,
                Keywords = seed.Keywords,
                IsActive = true,
                CreatedDate = syncedAt,
                UpdatedDate = syncedAt
            };

            categoryByName[category.Name] = category;
            newCategories.Add(category);
        }

        if (newCategories.Count > 0)
            await _schemaCategoryRepository.AddRangeAsync(newCategories).ConfigureAwait(false);

        var objectIds = objects.Select(x => x.Id).ToHashSet();

        var maps = await _schemaCategoryMapRepository
            .GetWhere(x => objectIds.Contains(x.NebimSchemaObjectId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var existingMapKeys = maps
            .Select(x => $"{x.NebimSchemaObjectId:N}|{x.NebimSchemaCategoryId:N}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var newMaps = new List<NebimSchemaCategoryMap>();

        foreach (var schemaObject in objects)
        {
            foreach (var seed in SchemaCategorySeeds)
            {
                if (!IsSchemaObjectMatchedToCategory(schemaObject, seed))
                    continue;

                if (!categoryByName.TryGetValue(seed.Name, out var category))
                    continue;

                var mapKey = $"{schemaObject.Id:N}|{category.Id:N}";
                if (!existingMapKeys.Add(mapKey))
                    continue;

                newMaps.Add(new NebimSchemaCategoryMap
                {
                    Id = Guid.NewGuid(),
                    NebimSchemaObjectId = schemaObject.Id,
                    NebimSchemaCategoryId = category.Id,
                    CreatedDate = syncedAt,
                    UpdatedDate = syncedAt
                });
            }
        }

        if (newMaps.Count > 0)
            await _schemaCategoryMapRepository.AddRangeAsync(newMaps).ConfigureAwait(false);

        if (newCategories.Count > 0 || newMaps.Count > 0)
            await _schemaCategoryMapRepository.SaveChangesAsync().ConfigureAwait(false);
    }

    private static bool IsSchemaObjectMatchedToCategory(NebimSchemaObject schemaObject, SchemaCategorySeed category)
    {
        var haystack = NormalizeForCategoryMatch($"{schemaObject.ObjectName} {schemaObject.BusinessName} {schemaObject.Description} {schemaObject.Domain}");
        if (string.IsNullOrWhiteSpace(haystack))
            return false;

        return category.MatchTokens.Any(token => haystack.Contains(token, StringComparison.Ordinal));
    }

    private static string NormalizeForCategoryMatch(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var normalized = value.ToLowerInvariant();
        normalized = normalized
            .Replace('ç', 'c')
            .Replace('ğ', 'g')
            .Replace('ı', 'i')
            .Replace('ö', 'o')
            .Replace('ş', 's')
            .Replace('ü', 'u');

        var builder = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
            builder.Append(char.IsLetterOrDigit(ch) ? ch : ' ');

        return builder.ToString();
    }

    private sealed record SchemaCategorySeed(
        string Name,
        string Description,
        string Keywords,
        IReadOnlyCollection<string> Tokens)
    {
        public IReadOnlyCollection<string> MatchTokens { get; } = Tokens
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => NormalizeToken(x))
            .Where(x => x.Length >= MinCategoryTokenLength)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        private static string NormalizeToken(string value)
        {
            var normalized = value.Trim().ToLowerInvariant();
            normalized = normalized
                .Replace('ç', 'c')
                .Replace('ğ', 'g')
                .Replace('ı', 'i')
                .Replace('ö', 'o')
                .Replace('ş', 's')
                .Replace('ü', 'u');
            return normalized;
        }
    }

    private async Task<List<NebimSourceObjectRow>> ReadMostUsedObjectsAsync(string connectionString, int top, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        var command = new CommandDefinition(
            MostUsedObjectsSql,
            parameters: new { top },
            commandTimeout: CommandTimeoutSeconds,
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<NebimSourceObjectRow>(command).ConfigureAwait(false);
        return rows.Where(x => !string.IsNullOrWhiteSpace(x.ObjectName)).ToList();
    }

    private async Task<List<NebimSourceObjectRow>> ReadSpecificObjectsAsync(
        string connectionString,
        IReadOnlyCollection<string> objectNames,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        var command = new CommandDefinition(
            SpecificObjectsSql,
            parameters: new { objectNames },
            commandTimeout: CommandTimeoutSeconds,
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<NebimSourceObjectRow>(command).ConfigureAwait(false);
        return rows.Where(x => !string.IsNullOrWhiteSpace(x.ObjectName)).ToList();
    }

    private async Task<List<NebimSourceColumnRow>> ReadColumnsAsync(string connectionString, IReadOnlyCollection<string> objectNames, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        var command = new CommandDefinition(
            ColumnsSql,
            parameters: new { objectNames },
            commandTimeout: CommandTimeoutSeconds,
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<NebimSourceColumnRow>(command).ConfigureAwait(false);
        return rows.ToList();
    }

    private async Task<List<NebimForeignKeyRow>> ReadForeignKeysAsync(string connectionString, IReadOnlyCollection<string> objectNames, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        var command = new CommandDefinition(
            ForeignKeysSql,
            parameters: new { objectNames },
            commandTimeout: CommandTimeoutSeconds,
            cancellationToken: cancellationToken);

        try
        {
            var rows = await connection.QueryAsync<NebimForeignKeyRow>(command).ConfigureAwait(false);
            return rows.ToList();
        }
        catch (SqlException ex)
        {
            _logger.LogWarning(ex, "Nebim foreign key metadatası okunamadı. JOIN kataloğu güncellenmiyor.");
            return [];
        }
    }

    private async Task<Dictionary<string, string>> ReadFieldDescriptionsAsync(string connectionString, CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = new SqlConnection(connectionString);
            var command = new CommandDefinition(
                FieldDescriptionsSql,
                commandTimeout: CommandTimeoutSeconds,
                cancellationToken: cancellationToken);

            var rows = await connection.QueryAsync<NebimFieldDescriptionRow>(command).ConfigureAwait(false);

            return rows
                .Where(x => !string.IsNullOrWhiteSpace(x.Field) && !string.IsNullOrWhiteSpace(x.Description))
                .GroupBy(x => x.Field!, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().Description!.Trim(), StringComparer.OrdinalIgnoreCase);
        }
        catch (SqlException ex)
        {
            _logger.LogWarning(ex, "NebimV3Master..bsField okunamadı. Kolon açıklamaları boş bırakılıyor.");
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Kaynak veritabanındaki FOREIGN KEY tanımlarını JOIN kataloğuna işler.
    /// Mevcut kayıtların <see cref="NebimSchemaRelation.IsAllowed"/> değeri korunur; böylece elle yapılan kısıtlamalar kaybolmaz.
    /// </summary>
    private async Task<int> SyncRelationsAsync(
        Guid companyId,
        string connectionString,
        IReadOnlyCollection<string> objectNames,
        IReadOnlyDictionary<string, NebimSchemaObject> objectMap,
        DateTime syncedAt,
        CancellationToken cancellationToken)
    {
        var foreignKeys = await ReadForeignKeysAsync(connectionString, objectNames, cancellationToken).ConfigureAwait(false);
        if (foreignKeys.Count == 0)
            return 0;

        var existingRelations = await _schemaRelationRepository
            .GetWhere(x => x.CompanyId == companyId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var newRelations = new List<NebimSchemaRelation>();

        foreach (var foreignKey in foreignKeys)
        {
            if (!objectMap.TryGetValue(BuildObjectKey(foreignKey.SourceSchemaName, foreignKey.SourceObjectName), out var sourceObject))
                continue;

            var relation = existingRelations.FirstOrDefault(x =>
                x.SourceObjectId == sourceObject.Id &&
                string.Equals(x.SourceColumnName, foreignKey.SourceColumnName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(x.TargetObjectName, foreignKey.TargetObjectName, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(x.TargetColumnName, foreignKey.TargetColumnName, StringComparison.OrdinalIgnoreCase));

            if (relation is null)
            {
                relation = new NebimSchemaRelation
                {
                    Id = Guid.NewGuid(),
                    CompanyId = companyId,
                    SourceObjectId = sourceObject.Id,
                    SourceColumnName = foreignKey.SourceColumnName,
                    TargetObjectName = foreignKey.TargetObjectName,
                    TargetColumnName = foreignKey.TargetColumnName,
                    CreatedDate = syncedAt,
                    IsAllowed = true
                };

                existingRelations.Add(relation);
                newRelations.Add(relation);
            }

            relation.SourceObjectName = foreignKey.SourceObjectName;
            relation.TargetSchemaName = foreignKey.TargetSchemaName;
            relation.ConstraintName = foreignKey.ConstraintName;
            relation.LastSyncedAt = syncedAt;
            relation.UpdatedDate = syncedAt;
        }

        if (newRelations.Count > 0)
            await _schemaRelationRepository.AddRangeAsync(newRelations).ConfigureAwait(false);

        await _schemaRelationRepository.SaveChangesAsync().ConfigureAwait(false);

        return existingRelations.Count;
    }

    private static string BuildObjectKey(string? schemaName, string objectName)
        => $"{schemaName ?? "dbo"}.{objectName}";

    private sealed class NebimSourceObjectRow
    {
        public string? ReferencedSchema { get; init; }
        public string ObjectName { get; init; } = string.Empty;
        public string? ObjectType { get; init; }
        public int ProcedureCount { get; init; }
    }

    private sealed class NebimSourceColumnRow
    {
        public string SchemaName { get; init; } = string.Empty;
        public string ObjectName { get; init; } = string.Empty;
        public string ColumnName { get; init; } = string.Empty;
        public string DataType { get; init; } = string.Empty;
        public short MaxLength { get; init; }
        public byte Precision { get; init; }
        public byte Scale { get; init; }
        public bool IsNullable { get; init; }
        public int ColumnOrder { get; init; }
    }

    private sealed class NebimFieldDescriptionRow
    {
        public string? Field { get; init; }
        public string? Description { get; init; }
    }

    private sealed class NebimForeignKeyRow
    {
        public string ConstraintName { get; init; } = string.Empty;
        public string SourceSchemaName { get; init; } = string.Empty;
        public string SourceObjectName { get; init; } = string.Empty;
        public string SourceColumnName { get; init; } = string.Empty;
        public string TargetSchemaName { get; init; } = string.Empty;
        public string TargetObjectName { get; init; } = string.Empty;
        public string TargetColumnName { get; init; } = string.Empty;
    }
}
