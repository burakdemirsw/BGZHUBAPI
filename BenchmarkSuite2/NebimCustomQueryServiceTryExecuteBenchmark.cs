using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Application.Repositories;
using Application.Services;
using Application.Services.Nebim;
using BenchmarkDotNet.Attributes;
using Domain.Entities;
using Domain.Entities.Common;
using Microsoft.Extensions.Logging.Abstractions;
using Persistance.Concretes.Services.Nebim;
using Microsoft.VSDiagnostics;

namespace Persistance.Benchmarks;
[CPUUsageDiagnoser]
public class NebimCustomQueryServiceTryExecuteBenchmark
{
    private Guid _companyId;
    private string _message = string.Empty;
    private NebimCustomQueryService _sut = null!;
    [GlobalSetup]
    public void Setup()
    {
        _companyId = Guid.NewGuid();
        _message = "en cok satan urunler ve cari hesap";
        var objects = BuildObjects(_companyId, 80);
        var columns = BuildColumns(_companyId, objects, 40);
        var relations = BuildRelations(_companyId, objects);
        var categories = BuildCategories();
        var maps = BuildCategoryMaps(objects, categories);
        _sut = new NebimCustomQueryService(new InMemorySchemaObjectRepository(objects), new InMemorySchemaCategoryRepository(categories), new InMemorySchemaCategoryMapRepository(maps), new InMemorySchemaColumnRepository(columns), new InMemorySchemaRelationRepository(relations), new InMemoryExecutionLogRepository(), new FakeConnectionResolver(), new FakePlannerClient(), new FakeSemanticService(), NullLogger<NebimCustomQueryService>.Instance);
    }

    [Benchmark]
    public Task<NebimCustomQueryResult> TryExecuteAsync_LoadCandidateTablesPath() => _sut.TryExecuteAsync(_companyId, _message, null, CancellationToken.None);
    private static List<NebimSchemaObject> BuildObjects(Guid companyId, int count)
    {
        var list = new List<NebimSchemaObject>(count);
        for (var i = 0; i < count; i++)
        {
            list.Add(new NebimSchemaObject { Id = Guid.NewGuid(), CompanyId = companyId, ObjectName = i % 2 == 0 ? $"trOrder{i}" : $"cdRef{i}", SchemaName = "dbo", ObjectType = "U", ProcedureCount = count - i, IsAllowed = true, LastSyncedAt = DateTime.UtcNow, BusinessName = i % 2 == 0 ? "Satis" : "Referans" });
        }

        return list;
    }

    private static List<NebimSchemaColumn> BuildColumns(Guid companyId, IReadOnlyList<NebimSchemaObject> objects, int perTable)
    {
        var list = new List<NebimSchemaColumn>(objects.Count * perTable);
        foreach (var obj in objects)
        {
            for (var i = 0; i < perTable; i++)
            {
                var name = i switch
                {
                    0 => "ItemCode",
                    1 => "Qty",
                    2 => "Amount",
                    3 => "OrderDate",
                    4 => "CurrAccCode",
                    _ => $"Col{i}"};
                list.Add(new NebimSchemaColumn { Id = Guid.NewGuid(), CompanyId = companyId, SchemaObjectId = obj.Id, ColumnName = name, DataType = i is 1 or 2 ? "decimal" : "nvarchar", ColumnOrder = i, IsAllowed = true, IsCoreColumn = i < 5, CoreOrder = i + 1, IsMetricSource = i is 1 or 2, IsDateField = i == 3, LastSyncedAt = DateTime.UtcNow });
            }
        }

        return list;
    }

    private static List<NebimSchemaRelation> BuildRelations(Guid companyId, IReadOnlyList<NebimSchemaObject> objects)
    {
        var list = new List<NebimSchemaRelation>();
        for (var i = 0; i < objects.Count - 1; i++)
        {
            list.Add(new NebimSchemaRelation { Id = Guid.NewGuid(), CompanyId = companyId, SourceObjectId = objects[i].Id, SourceObjectName = objects[i].ObjectName, SourceColumnName = "ItemCode", TargetObjectName = objects[i + 1].ObjectName, TargetColumnName = "ItemCode", TargetSchemaName = "dbo", ConstraintName = $"FK_{i}", IsAllowed = true, LastSyncedAt = DateTime.UtcNow });
        }

        return list;
    }

    private static List<NebimSchemaCategory> BuildCategories() => [new NebimSchemaCategory
    {
        Id = Guid.NewGuid(),
        Name = "sales",
        Keywords = "satis,order",
        IsActive = true
    }, new NebimSchemaCategory
    {
        Id = Guid.NewGuid(),
        Name = "reference",
        Keywords = "cari,hesap",
        IsActive = true
    }

    ];
    private static List<NebimSchemaCategoryMap> BuildCategoryMaps(IReadOnlyList<NebimSchemaObject> objects, IReadOnlyList<NebimSchemaCategory> categories)
    {
        var list = new List<NebimSchemaCategoryMap>(objects.Count);
        for (var i = 0; i < objects.Count; i++)
        {
            list.Add(new NebimSchemaCategoryMap { Id = Guid.NewGuid(), NebimSchemaObjectId = objects[i].Id, NebimSchemaCategoryId = categories[i % categories.Count].Id });
        }

        return list;
    }

    private abstract class InMemoryRepositoryBase<T>(IReadOnlyCollection<T> data) : IRepository<T> where T : BaseEntity
    {
        protected readonly IReadOnlyCollection<T> Data = data;
        public IQueryable<T> GetAll(bool tracking = true) => Data.AsQueryable();
        public IQueryable<T> GetWhere(Expression<Func<T, bool>> predicate, bool tracking = true) => Data.AsQueryable().Where(predicate);
        public Task<T> GetByIdAsync(Guid id) => Task.FromResult(Data.First(x => x.Id == id));
        public Task<T> GetSingleAsync(Expression<Func<T, bool>> predicate, bool tracking = true) => Task.FromResult(Data.AsQueryable().First(predicate));
        public Task<bool> AddAsync(T entity) => Task.FromResult(false);
        public Task<bool> AddRangeAsync(IEnumerable<T> entities) => Task.FromResult(false);
        public bool Update(T entity) => false;
        public bool Remove(T entity) => false;
        public bool RemoveRange(IEnumerable<T> entities) => false;
        public Task<int> SaveChangesAsync() => Task.FromResult(0);
    }

    private sealed class InMemorySchemaObjectRepository(IReadOnlyCollection<NebimSchemaObject> data) : InMemoryRepositoryBase<NebimSchemaObject>(data), INebimSchemaObjectRepository;
    private sealed class InMemorySchemaColumnRepository(IReadOnlyCollection<NebimSchemaColumn> data) : InMemoryRepositoryBase<NebimSchemaColumn>(data), INebimSchemaColumnRepository;
    private sealed class InMemorySchemaRelationRepository(IReadOnlyCollection<NebimSchemaRelation> data) : InMemoryRepositoryBase<NebimSchemaRelation>(data), INebimSchemaRelationRepository;
    private sealed class InMemorySchemaCategoryRepository(IReadOnlyCollection<NebimSchemaCategory> data) : InMemoryRepositoryBase<NebimSchemaCategory>(data), INebimSchemaCategoryRepository;
    private sealed class InMemorySchemaCategoryMapRepository(IReadOnlyCollection<NebimSchemaCategoryMap> data) : InMemoryRepositoryBase<NebimSchemaCategoryMap>(data), INebimSchemaCategoryMapRepository;
    private sealed class InMemoryExecutionLogRepository : InMemoryRepositoryBase<NebimCustomQueryExecutionLog>, INebimCustomQueryExecutionLogRepository
    {
        public InMemoryExecutionLogRepository() : base(Array.Empty<NebimCustomQueryExecutionLog>())
        {
        }

        public Task<IReadOnlyList<NebimCustomQueryExecutionLog>> GetSuccessfulExamplesAsync(Guid companyId, int take, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<NebimCustomQueryExecutionLog>>(Array.Empty<NebimCustomQueryExecutionLog>());
    }

    private sealed class FakeConnectionResolver : INebimConnectionResolver
    {
        public Task<string> ResolveAsync(Guid companyId, CancellationToken cancellationToken = default) => Task.FromResult(string.Empty);
    }

    private sealed class FakePlannerClient : ILlmPlannerClient
    {
        public Task<LlmPlannerResult> GeneratePlanJsonAsync(string userMessage, string plannerInstructions, AiRequestLogContext? logContext = null, CancellationToken cancellationToken = default) => Task.FromResult(new LlmPlannerResult(false, null, "skip", "fake", null, false, null));
    }

    private sealed class FakeSemanticService : INebimSchemaSemanticService
    {
        public Task<string?> InferDomainAsync(Guid companyId, string objectName, CancellationToken cancellationToken = default) => Task.FromResult<string?>(null);
        public Task<int?> GetCoreOrderAsync(Guid companyId, string? domain, string columnName, CancellationToken cancellationToken = default) => Task.FromResult<int?>(null);
        public Task<IReadOnlyList<NebimConceptColumnMatch>> ResolveConceptColumnsAsync(Guid companyId, IReadOnlySet<string> availableColumnNames, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<NebimConceptColumnMatch>>(Array.Empty<NebimConceptColumnMatch>());
        public Task<bool> IsConceptColumnAsync(Guid companyId, string columnName, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<int> SeedDefaultRulesAsync(Guid companyId, CancellationToken cancellationToken = default) => Task.FromResult(0);
        public void InvalidateCache(Guid companyId)
        {
        }
    }
}