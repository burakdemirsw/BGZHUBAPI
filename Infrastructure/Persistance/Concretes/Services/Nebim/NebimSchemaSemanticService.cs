using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Repositories;
using Application.Services.Nebim;
using Domain.Constants;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Persistance.Concretes.Services.Nebim;

/// <summary>
/// Nebim şema semantiğini NebimSemanticRules tablosundan okur.
/// Tabloda şirkete ait kural yoksa <see cref="NebimSchemaSemanticDefaults"/> içindeki
/// varsayılan kural setine düşer, böylece sistem kural girilmeden de çalışır.
/// Kurallar şirket bazında 10 dakika cache'lenir.
/// </summary>
public sealed class NebimSchemaSemanticService : INebimSchemaSemanticService
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(10);
    private const string CacheKeyPrefix = "nebim-semantic-rules:";

    private readonly INebimSemanticRuleRepository _ruleRepository;
    private readonly IMemoryCache _cache;

    public NebimSchemaSemanticService(INebimSemanticRuleRepository ruleRepository, IMemoryCache cache)
    {
        ArgumentNullException.ThrowIfNull(ruleRepository);
        ArgumentNullException.ThrowIfNull(cache);

        _ruleRepository = ruleRepository;
        _cache = cache;
    }

    public async Task<string?> InferDomainAsync(Guid companyId, string objectName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(objectName))
            return null;

        var rules = await GetRulesAsync(companyId, cancellationToken).ConfigureAwait(false);
        var normalized = objectName.ToLowerInvariant();

        foreach (var (keyword, domain) in rules.DomainKeywords)
        {
            if (normalized.Contains(keyword, StringComparison.Ordinal))
                return domain;
        }

        return null;
    }

    public async Task<int?> GetCoreOrderAsync(Guid companyId, string? domain, string columnName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(columnName))
            return null;

        var rules = await GetRulesAsync(companyId, cancellationToken).ConfigureAwait(false);
        var coreColumns = ResolveCoreColumns(rules, domain);

        for (var i = 0; i < coreColumns.Count; i++)
        {
            if (string.Equals(coreColumns[i], columnName, StringComparison.OrdinalIgnoreCase))
                return i + 1;
        }

        return null;
    }

    public async Task<IReadOnlyList<NebimConceptColumnMatch>> ResolveConceptColumnsAsync(
        Guid companyId,
        IReadOnlySet<string> availableColumnNames,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(availableColumnNames);

        var rules = await GetRulesAsync(companyId, cancellationToken).ConfigureAwait(false);
        var result = new List<NebimConceptColumnMatch>();

        foreach (var (concept, candidates) in rules.ConceptColumns)
        {
            var matched = candidates.Where(availableColumnNames.Contains).ToList();
            if (matched.Count > 0)
                result.Add(new NebimConceptColumnMatch(concept, matched));
        }

        return result;
    }

    public async Task<bool> IsConceptColumnAsync(Guid companyId, string columnName, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(columnName))
            return false;

        var rules = await GetRulesAsync(companyId, cancellationToken).ConfigureAwait(false);

        return rules.ConceptColumns.Any(entry =>
            entry.Columns.Contains(columnName, StringComparer.OrdinalIgnoreCase));
    }

    public async Task<int> SeedDefaultRulesAsync(Guid companyId, CancellationToken cancellationToken = default)
    {
        if (companyId == Guid.Empty)
            throw new ArgumentException("CompanyId boş olamaz.", nameof(companyId));

        var hasRules = await _ruleRepository
            .GetWhere(r => r.CompanyId == companyId, tracking: false)
            .AnyAsync(cancellationToken)
            .ConfigureAwait(false);

        if (hasRules)
            return 0;

        var seed = NebimSchemaSemanticDefaults.BuildSeedRules(companyId);
        await _ruleRepository.AddRangeAsync(seed).ConfigureAwait(false);
        await _ruleRepository.SaveChangesAsync().ConfigureAwait(false);

        InvalidateCache(companyId);

        return seed.Count;
    }

    public void InvalidateCache(Guid companyId) => _cache.Remove(CacheKeyPrefix + companyId);

    private static IReadOnlyList<string> ResolveCoreColumns(SemanticRuleSet rules, string? domain)
    {
        if (!string.IsNullOrWhiteSpace(domain) && rules.CoreColumnsByDomain.TryGetValue(domain, out var columns))
            return columns;

        return rules.CoreColumnsByDomain.TryGetValue(NebimSchemaSemanticDefaults.FallbackDomainKey, out var fallback)
            ? fallback
            : [];
    }

    private async Task<SemanticRuleSet> GetRulesAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var cacheKey = CacheKeyPrefix + companyId;
        if (_cache.TryGetValue(cacheKey, out SemanticRuleSet? cached) && cached is not null)
            return cached;

        var rows = await _ruleRepository
            .GetWhere(r => r.CompanyId == companyId && r.IsActive, tracking: false)
            .OrderBy(r => r.Priority)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var ruleSet = BuildRuleSet(rows.Count > 0 ? rows : NebimSchemaSemanticDefaults.BuildSeedRules(companyId));

        _cache.Set(cacheKey, ruleSet, CacheDuration);

        return ruleSet;
    }

    private static SemanticRuleSet BuildRuleSet(IReadOnlyList<NebimSemanticRule> rows)
    {
        var domainKeywords = rows
            .Where(r => string.Equals(r.RuleType, NebimSemanticRuleTypes.DomainKeyword, StringComparison.OrdinalIgnoreCase))
            .OrderBy(r => r.Priority)
            .Select(r => (Keyword: r.RuleKey.ToLowerInvariant(), Domain: r.RuleValue))
            .ToList();

        var coreColumnsByDomain = rows
            .Where(r => string.Equals(r.RuleType, NebimSemanticRuleTypes.CoreColumn, StringComparison.OrdinalIgnoreCase))
            .GroupBy(r => r.RuleKey, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<string>)g.OrderBy(r => r.Priority).Select(r => r.RuleValue).ToList(),
                StringComparer.OrdinalIgnoreCase);

        var conceptColumns = rows
            .Where(r => string.Equals(r.RuleType, NebimSemanticRuleTypes.ConceptColumn, StringComparison.OrdinalIgnoreCase))
            .GroupBy(r => r.RuleKey, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Min(r => r.Priority))
            .Select(g => (Concept: g.Key, Columns: (IReadOnlyList<string>)g.OrderBy(r => r.Priority).Select(r => r.RuleValue).ToList()))
            .ToList();

        return new SemanticRuleSet(domainKeywords, coreColumnsByDomain, conceptColumns);
    }

    private sealed record SemanticRuleSet(
        IReadOnlyList<(string Keyword, string Domain)> DomainKeywords,
        IReadOnlyDictionary<string, IReadOnlyList<string>> CoreColumnsByDomain,
        IReadOnlyList<(string Concept, IReadOnlyList<string> Columns)> ConceptColumns);
}
