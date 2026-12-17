using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.BackgroundJobs;
using Application.Repositories;
using Application.Services.BackgroundJobs;
using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Persistance.Concretes.Services.BackgroundJobs;

/// <summary>
/// Arka plan işlerinin SQL'den yönetimi. Her işin parametreleri dbo.BackgroundJobSettingDefinitions'ta tanımlıdır
/// (tip, varsayılan, sınırlar), değerleri dbo.BackgroundJobSettings'tedir. Kilit ve çalışma sonucu tek UPDATE ile
/// (ExecuteUpdate) yazılır: birden fazla sunucuda aynı işi yalnızca kilidi alan örnek çalıştırır.
/// </summary>
public sealed class BackgroundJobService(
    IBackgroundJobRepository jobRepository,
    IBackgroundJobSettingDefinitionRepository settingDefinitionRepository,
    IBackgroundJobSettingRepository settingRepository,
    ILogger<BackgroundJobService> logger) : IBackgroundJobService
{
    // Zamanlayıcı DB'yi 15 saniyede bir okur; daha kısa aralık anlamsızdır.
    private const int MinIntervalSeconds = 15;
    private const int MaxIntervalSeconds = 7 * 24 * 60 * 60;
    private const int MinLockTimeoutSeconds = 60;
    private const int MaxLockTimeoutSeconds = 24 * 60 * 60;
    private const int MaxParallelismLimit = 64;
    private const int MaxErrorMessageLength = 2000;
    private const int MaxValueLength = 1000;
    private const int MaxKeyLength = 100;

    private static readonly string[] DataTypes =
    [
        BackgroundJobSettingDataTypes.Int,
        BackgroundJobSettingDataTypes.Decimal,
        BackgroundJobSettingDataTypes.Bool,
        BackgroundJobSettingDataTypes.String
    ];

    // İş başına geçerli parametre değerleri scope boyunca bir kez okunur (senkronda aynı ayar yüzlerce kez istenir).
    private readonly Dictionary<string, Dictionary<string, string?>> _settingsCache = new(StringComparer.OrdinalIgnoreCase);

    // ══════════════════════════════════════════════════════════════
    // Zamanlayıcı
    // ══════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task EnsureRegisteredAsync(BackgroundJobDefinition definition, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(definition);

        var now = DateTime.UtcNow;
        var job = await jobRepository
            .GetWhere(j => j.Code == definition.Code)
            .Include(j => j.SettingDefinitions)
            .FirstOrDefaultAsync(cancellationToken);

        if (job is null)
        {
            job = new BackgroundJob
            {
                Id = Guid.NewGuid(),
                Code = definition.Code,
                Name = definition.Name,
                Description = definition.Description,
                IsEnabled = definition.IsEnabled,
                IntervalSeconds = Math.Clamp(definition.IntervalSeconds, MinIntervalSeconds, MaxIntervalSeconds),
                MaxParallelism = definition.MaxParallelism,
                LockTimeoutSeconds = Math.Clamp(definition.LockTimeoutSeconds, MinLockTimeoutSeconds, MaxLockTimeoutSeconds),
                NextRunDate = now,
                CreatedDate = now,
                UpdatedDate = now
            };
            await jobRepository.AddAsync(job);
        }

        // Yeni sürümde eklenen parametreler mevcut işe de tanımlanır; var olan tanımlara ve değerlere dokunulmaz.
        // Tanım repository'ye eklenir, işin listesine değil: Id'si verilmiş yeni kayıt var olan işin listesine eklenirse
        // EF onu var olan kayıt sayar (Modified), UPDATE 0 satır etkiler ve kayıt hiç yazılmaz.
        var existingKeys = job.SettingDefinitions.Select(d => d.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var sortOrder = job.SettingDefinitions.Count == 0 ? 0 : job.SettingDefinitions.Max(d => d.SortOrder);
        foreach (var seed in definition.Settings)
        {
            if (!existingKeys.Add(seed.Key))
                continue;

            sortOrder += 10;
            await settingDefinitionRepository.AddAsync(new BackgroundJobSettingDefinition
            {
                Id = Guid.NewGuid(),
                BackgroundJobId = job.Id,
                Key = seed.Key,
                DisplayName = seed.DisplayName,
                Description = seed.Description,
                DataType = seed.DataType,
                InputType = ResolveInputType(seed.DataType),
                DefaultValue = seed.DefaultValue,
                MinValue = seed.MinValue,
                MaxValue = seed.MaxValue,
                SortOrder = sortOrder,
                IsActive = true,
                CreatedDate = now,
                UpdatedDate = now
            });
        }

        try
        {
            await jobRepository.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            // Başka bir örnek aynı anda açtıysa (UNIQUE Code / Key) satırlar zaten vardır.
            logger.LogWarning(ex, "Arka plan işi kaydedilemedi (başka bir örnek açmış olabilir). Code={Code}", definition.Code);
        }
    }

    /// <inheritdoc />
    public async Task<BackgroundJobLease?> TryAcquireAsync(string code, string instanceName, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var job = await jobRepository
            .GetWhere(j => j.Code == code, tracking: false)
            .Select(j => new { j.Id, j.Code, j.IsEnabled, j.NextRunDate, j.LockedUntil, j.LockedBy, j.LockTimeoutSeconds, j.MaxParallelism })
            .FirstOrDefaultAsync(cancellationToken);

        if (job is null || !job.IsEnabled || job.NextRunDate > now)
            return null;

        // Yayında zorla kapatılan örnek kilidini bırakamaz; artık çalışmıyorsa kilit süresinin dolması beklenmez.
        string? goneInstance = null;
        if (job.LockedUntil >= now)
        {
            if (!BackgroundJobInstance.IsGone(job.LockedBy))
                return null;
            goneInstance = job.LockedBy;
        }

        var lockedUntil = now.AddSeconds(Math.Max(MinLockTimeoutSeconds, job.LockTimeoutSeconds));
        var affected = await jobRepository
            .GetWhere(j => j.Id == job.Id && j.IsEnabled && j.NextRunDate <= now
                && (j.LockedUntil == null || j.LockedUntil < now || (goneInstance != null && j.LockedBy == goneInstance)), tracking: false)
            .ExecuteUpdateAsync(set => set
                .SetProperty(j => j.LockedUntil, lockedUntil)
                .SetProperty(j => j.LockedBy, instanceName)
                .SetProperty(j => j.LastRunStartDate, now)
                .SetProperty(j => j.LastRunStatus, (byte)BackgroundJobRunStatus.Running)
                .SetProperty(j => j.UpdatedDate, now), cancellationToken);

        if (affected != 1)
            return null;

        if (goneInstance is not null)
            logger.LogWarning("Yarıda kalan arka plan işi devralındı. Code={Code}, Instance={Instance}", job.Code, goneInstance);
        return new BackgroundJobLease(job.Id, job.Code, job.MaxParallelism, now);
    }

    /// <inheritdoc />
    public async Task CompleteAsync(BackgroundJobLease lease, bool isSuccess, int? processedCount, string? errorMessage, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(lease);

        var now = DateTime.UtcNow;

        // Aralık çalışma sırasında değiştirilmiş olabilir; güncel değer okunur.
        var intervalSeconds = await jobRepository
            .GetWhere(j => j.Id == lease.JobId, tracking: false)
            .Select(j => j.IntervalSeconds)
            .FirstOrDefaultAsync(cancellationToken);
        var nextRunDate = now.AddSeconds(Math.Max(MinIntervalSeconds, intervalSeconds));
        var message = isSuccess ? null : Truncate(errorMessage, MaxErrorMessageLength);
        var durationMs = (long)(now - lease.StartedDate).TotalMilliseconds;

        await jobRepository
            .GetWhere(j => j.Id == lease.JobId, tracking: false)
            .ExecuteUpdateAsync(set => set
                .SetProperty(j => j.LockedUntil, (DateTime?)null)
                .SetProperty(j => j.LockedBy, (string?)null)
                .SetProperty(j => j.LastRunEndDate, now)
                .SetProperty(j => j.LastRunStatus, (byte)(isSuccess ? BackgroundJobRunStatus.Success : BackgroundJobRunStatus.Error))
                .SetProperty(j => j.LastErrorMessage, message)
                .SetProperty(j => j.LastDurationMs, durationMs)
                .SetProperty(j => j.LastProcessedCount, processedCount)
                .SetProperty(j => j.NextRunDate, nextRunDate)
                .SetProperty(j => j.UpdatedDate, now), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<T> BindSettingsAsync<T>(string code, T defaults, CancellationToken cancellationToken = default) where T : class, new()
    {
        ArgumentNullException.ThrowIfNull(defaults);

        if (!_settingsCache.TryGetValue(code, out var settings))
        {
            // Pasif tanım okunmaz; değer satırı yoksa tanımın varsayılanı geçerlidir.
            var rows = await settingDefinitionRepository
                .GetWhere(d => d.BackgroundJob.Code == code && d.IsActive, tracking: false)
                .Select(d => new { d.Key, d.DefaultValue, Value = d.Settings.Select(s => s.Value).FirstOrDefault() })
                .ToListAsync(cancellationToken);

            settings = rows.ToDictionary(r => r.Key, r => ResolveEffectiveValue(r.Value, r.DefaultValue), StringComparer.OrdinalIgnoreCase);
            _settingsCache[code] = settings;
        }

        // appsettings değerleri kopyalanır, üzerine DB değerleri uygulanır; IOptions örneği değişmez.
        var effective = JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(defaults)) ?? new T();

        foreach (var (key, value) in settings)
        {
            if (value is null)
                continue;

            try
            {
                new ConfigurationBuilder()
                    .AddInMemoryCollection([new KeyValuePair<string, string?>(key, value)])
                    .Build()
                    .Bind(effective);
            }
            catch (InvalidOperationException ex)
            {
                // Doğrulamadan geçmemiş eski değer işi durdurmaz; appsettings değeri geçerli kalır.
                logger.LogWarning(ex, "Arka plan işi parametresi uygulanamadı. Code={Code}, Key={Key}, Value={Value}", code, key, value);
            }
        }

        return effective;
    }

    // ══════════════════════════════════════════════════════════════
    // Yönetim
    // ══════════════════════════════════════════════════════════════

    /// <inheritdoc />
    public async Task<List<BackgroundJobResponse>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var jobs = await jobRepository
            .GetAll(tracking: false)
            .Include(j => j.SettingDefinitions).ThenInclude(d => d.Settings)
            .OrderBy(j => j.SortOrder).ThenBy(j => j.Code)
            .ToListAsync(cancellationToken);

        return jobs.Select(MapToResponse).ToList();
    }

    /// <inheritdoc />
    public async Task<BackgroundJobResponse> GetByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        var normalized = code?.Trim() ?? string.Empty;
        var job = await jobRepository
            .GetWhere(j => j.Code == normalized, tracking: false)
            .Include(j => j.SettingDefinitions).ThenInclude(d => d.Settings)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw AppErrors.BackgroundJobNotFound(normalized);

        return MapToResponse(job);
    }

    /// <inheritdoc />
    public async Task UpdateAsync(string code, UpdateBackgroundJobRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.IntervalSeconds is < MinIntervalSeconds or > MaxIntervalSeconds)
            throw AppErrors.BackgroundJobInvalidRequest($"IntervalSeconds {MinIntervalSeconds} ile {MaxIntervalSeconds} arasında olmalıdır.");
        if (request.MaxParallelism is < 1 or > MaxParallelismLimit)
            throw AppErrors.BackgroundJobInvalidRequest($"MaxParallelism 1 ile {MaxParallelismLimit} arasında olmalıdır.");
        if (request.LockTimeoutSeconds is < MinLockTimeoutSeconds or > MaxLockTimeoutSeconds)
            throw AppErrors.BackgroundJobInvalidRequest($"LockTimeoutSeconds {MinLockTimeoutSeconds} ile {MaxLockTimeoutSeconds} arasında olmalıdır.");

        var job = await FindJobAsync(code, cancellationToken);
        var now = DateTime.UtcNow;

        // Kapalıyken açılan iş beklemeden sıraya girer.
        if (request.IsEnabled == true && !job.IsEnabled)
            job.NextRunDate = now;

        job.IsEnabled = request.IsEnabled ?? job.IsEnabled;
        job.IntervalSeconds = request.IntervalSeconds ?? job.IntervalSeconds;
        job.MaxParallelism = request.MaxParallelism ?? job.MaxParallelism;
        job.LockTimeoutSeconds = request.LockTimeoutSeconds ?? job.LockTimeoutSeconds;
        job.UpdatedDate = now;
        await jobRepository.SaveChangesAsync();
    }

    /// <inheritdoc />
    public async Task UpsertSettingAsync(string code, string settingKey, UpsertBackgroundJobSettingRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var definition = await FindDefinitionAsync(code, settingKey, cancellationToken);
        var now = DateTime.UtcNow;
        var setting = definition.Settings.FirstOrDefault();

        // Boş değer "varsayılana dön" demektir; zorunlu parametrede varsayılan da yoksa kabul edilmez.
        if (string.IsNullOrWhiteSpace(request.Value))
        {
            if (definition.IsRequired && string.IsNullOrWhiteSpace(definition.DefaultValue))
                throw AppErrors.BackgroundJobSettingValueInvalid(definition.Key, "zorunlu parametrenin değeri boş olamaz.");

            if (setting is not null)
                settingRepository.Remove(setting);
            await settingRepository.SaveChangesAsync();
            return;
        }

        var value = NormalizeValue(definition.Key, definition.DataType, request.Value, definition.MinValue, definition.MaxValue);
        if (setting is null)
        {
            await settingRepository.AddAsync(new BackgroundJobSetting
            {
                Id = Guid.NewGuid(),
                SettingDefinitionId = definition.Id,
                Value = value,
                CreatedDate = now,
                UpdatedDate = now
            });
        }
        else
        {
            setting.Value = value;
            setting.UpdatedDate = now;
        }

        await settingRepository.SaveChangesAsync();
    }

    /// <inheritdoc />
    public async Task DeleteSettingAsync(string code, string settingKey, CancellationToken cancellationToken = default)
    {
        var definition = await FindDefinitionAsync(code, settingKey, cancellationToken);
        if (definition.IsRequired && string.IsNullOrWhiteSpace(definition.DefaultValue))
            throw AppErrors.BackgroundJobSettingValueInvalid(definition.Key, "zorunlu parametrenin varsayılanı olmadığı için değeri silinemez.");

        settingRepository.RemoveRange(definition.Settings);
        await settingRepository.SaveChangesAsync();
    }

    /// <inheritdoc />
    public async Task<List<BackgroundJobSettingResponse>> GetSettingDefinitionsAsync(string code, CancellationToken cancellationToken = default)
    {
        var jobId = await GetJobIdAsync(code, cancellationToken);
        var definitions = await settingDefinitionRepository
            .GetWhere(d => d.BackgroundJobId == jobId, tracking: false)
            .Include(d => d.Settings)
            .OrderBy(d => d.SortOrder).ThenBy(d => d.Key)
            .ToListAsync(cancellationToken);

        return definitions.Select(MapToSettingResponse).ToList();
    }

    /// <inheritdoc />
    public async Task<BackgroundJobSettingResponse> GetSettingDefinitionAsync(string code, string settingKey, CancellationToken cancellationToken = default)
    {
        var definition = await FindDefinitionAsync(code, settingKey, cancellationToken);
        return MapToSettingResponse(definition);
    }

    /// <inheritdoc />
    public async Task<BackgroundJobSettingResponse> CreateSettingDefinitionAsync(string code, CreateBackgroundJobSettingDefinitionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var jobId = await GetJobIdAsync(code, cancellationToken);
        var key = NullIfEmpty(request.Key) ?? throw AppErrors.BackgroundJobInvalidRequest("Key zorunludur.");
        if (key.Length > MaxKeyLength)
            throw AppErrors.BackgroundJobInvalidRequest($"Key en fazla {MaxKeyLength} karakter olabilir.");

        var dataType = NullIfEmpty(request.DataType)?.ToLowerInvariant();
        if (dataType is null || !DataTypes.Contains(dataType))
            throw AppErrors.BackgroundJobInvalidRequest($"DataType {string.Join(", ", DataTypes)} olmalıdır.");

        if (await settingDefinitionRepository.GetWhere(d => d.BackgroundJobId == jobId && d.Key == key, tracking: false).AnyAsync(cancellationToken))
            throw AppErrors.BackgroundJobSettingAlreadyExists(code.Trim(), key);

        var (defaultValue, minValue, maxValue) = NormalizeDefinitionValues(
            key, dataType, NullIfEmpty(request.DefaultValue), NullIfEmpty(request.MinValue), NullIfEmpty(request.MaxValue));

        // Yeni tanımın henüz değeri olmadığından zorunlu parametre varsayılansız açılamaz.
        if (request.IsRequired && defaultValue is null)
            throw AppErrors.BackgroundJobSettingValueInvalid(key, "zorunlu parametrenin varsayılanı olmalıdır.");

        var sortOrder = request.SortOrder ?? (await settingDefinitionRepository
            .GetWhere(d => d.BackgroundJobId == jobId, tracking: false)
            .MaxAsync(d => (int?)d.SortOrder, cancellationToken) ?? 0) + 10;

        var now = DateTime.UtcNow;
        var definition = new BackgroundJobSettingDefinition
        {
            Id = Guid.NewGuid(),
            BackgroundJobId = jobId,
            Key = key,
            DisplayName = NullIfEmpty(request.DisplayName) ?? key,
            Description = NullIfEmpty(request.Description),
            DataType = dataType,
            InputType = ResolveInputType(dataType),
            IsRequired = request.IsRequired,
            DefaultValue = defaultValue,
            MinValue = minValue,
            MaxValue = maxValue,
            SortOrder = sortOrder,
            IsActive = request.IsActive,
            CreatedDate = now,
            UpdatedDate = now
        };

        await settingDefinitionRepository.AddAsync(definition);
        await settingDefinitionRepository.SaveChangesAsync();
        return MapToSettingResponse(definition);
    }

    /// <inheritdoc />
    public async Task UpdateSettingDefinitionAsync(string code, string settingKey, UpdateBackgroundJobSettingDefinitionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var definition = await FindDefinitionAsync(code, settingKey, cancellationToken);
        var (defaultValue, minValue, maxValue) = NormalizeDefinitionValues(
            definition.Key,
            definition.DataType,
            request.DefaultValue is null ? definition.DefaultValue : NullIfEmpty(request.DefaultValue),
            request.MinValue is null ? definition.MinValue : NullIfEmpty(request.MinValue),
            request.MaxValue is null ? definition.MaxValue : NullIfEmpty(request.MaxValue));

        var isRequired = request.IsRequired ?? definition.IsRequired;
        if (isRequired && defaultValue is null && definition.Settings.All(s => string.IsNullOrWhiteSpace(s.Value)))
            throw AppErrors.BackgroundJobSettingValueInvalid(definition.Key, "zorunlu parametrenin varsayılanı veya değeri olmalıdır.");

        definition.DisplayName = NullIfEmpty(request.DisplayName) ?? definition.DisplayName;
        definition.Description = request.Description is null ? definition.Description : NullIfEmpty(request.Description);
        definition.DefaultValue = defaultValue;
        definition.MinValue = minValue;
        definition.MaxValue = maxValue;
        definition.IsRequired = isRequired;
        definition.SortOrder = request.SortOrder ?? definition.SortOrder;
        definition.IsActive = request.IsActive ?? definition.IsActive;
        definition.UpdatedDate = DateTime.UtcNow;
        await settingDefinitionRepository.SaveChangesAsync();
    }

    /// <inheritdoc />
    public async Task DeleteSettingDefinitionAsync(string code, string settingKey, CancellationToken cancellationToken = default)
    {
        // Değer ve extension bağları FK cascade ile silinir. Kodda seed'i olan tanım sonraki açılışta varsayılanlarıyla
        // geri eklenir; böyle bir parametreyi kalıcı devre dışı bırakmak için IsActive = false kullanılır.
        var definition = await FindDefinitionAsync(code, settingKey, cancellationToken);
        settingDefinitionRepository.Remove(definition);
        await settingDefinitionRepository.SaveChangesAsync();
    }

    /// <inheritdoc />
    public async Task RunNowAsync(string code, CancellationToken cancellationToken = default)
    {
        var job = await FindJobAsync(code, cancellationToken);
        if (!job.IsEnabled)
            throw AppErrors.BackgroundJobDisabled(job.Code);

        job.NextRunDate = DateTime.UtcNow;
        job.UpdatedDate = job.NextRunDate;
        await jobRepository.SaveChangesAsync();
    }

    // ══════════════════════════════════════════════════════════════
    // Yardımcılar
    // ══════════════════════════════════════════════════════════════

    private async Task<BackgroundJob> FindJobAsync(string code, CancellationToken cancellationToken)
    {
        var normalized = code?.Trim() ?? string.Empty;
        return await jobRepository.GetSingleAsync(j => j.Code == normalized)
            ?? throw AppErrors.BackgroundJobNotFound(normalized);
    }

    private async Task<Guid> GetJobIdAsync(string code, CancellationToken cancellationToken)
    {
        var normalized = code?.Trim() ?? string.Empty;
        var jobId = await jobRepository
            .GetWhere(j => j.Code == normalized, tracking: false)
            .Select(j => (Guid?)j.Id)
            .FirstOrDefaultAsync(cancellationToken);

        return jobId ?? throw AppErrors.BackgroundJobNotFound(normalized);
    }

    private async Task<BackgroundJobSettingDefinition> FindDefinitionAsync(string code, string settingKey, CancellationToken cancellationToken)
    {
        var jobId = await GetJobIdAsync(code, cancellationToken);
        var key = settingKey?.Trim() ?? string.Empty;

        return await settingDefinitionRepository
            .GetWhere(d => d.BackgroundJobId == jobId && d.Key == key)
            .Include(d => d.Settings)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw AppErrors.BackgroundJobSettingNotFound(code.Trim(), key);
    }

    /// <summary>
    /// Tanımın sınırlarını ve varsayılanını doğrular: sınırlar sayısal ve alt ≤ üst olmalı, varsayılan tipe ve
    /// (yeni) sınırlara uymalı. Varsayılan saklanacak biçime çevrilir.
    /// </summary>
    private static (string? DefaultValue, string? MinValue, string? MaxValue) NormalizeDefinitionValues(
        string key, string dataType, string? defaultValue, string? minValue, string? maxValue)
    {
        if (minValue is not null)
            NormalizeValue(key, BackgroundJobSettingDataTypes.Decimal, minValue, null, null);
        if (maxValue is not null)
            NormalizeValue(key, BackgroundJobSettingDataTypes.Decimal, maxValue, null, null);
        if (TryParseBound(minValue) is { } min && TryParseBound(maxValue) is { } max && min > max)
            throw AppErrors.BackgroundJobSettingValueInvalid(key, "alt sınır üst sınırdan büyük olamaz.");

        var normalizedDefault = defaultValue is null ? null : NormalizeValue(key, dataType, defaultValue, minValue, maxValue);
        return (normalizedDefault, minValue, maxValue);
    }

    /// <summary>
    /// Değeri tanımdaki tipe göre doğrular ve saklanacak biçime çevirir (sayılar invariant, bool true/false).
    /// Sayısal tiplerde alt/üst sınır (dahil) kontrol edilir.
    /// </summary>
    private static string NormalizeValue(string key, string dataType, string rawValue, string? minValue, string? maxValue)
    {
        var value = rawValue.Trim();
        if (value.Length > MaxValueLength)
            throw AppErrors.BackgroundJobSettingValueInvalid(key, $"en fazla {MaxValueLength} karakter olabilir.");

        switch (dataType)
        {
            case BackgroundJobSettingDataTypes.Int:
                if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var intValue))
                    throw AppErrors.BackgroundJobSettingValueInvalid(key, "tam sayı olmalıdır.");
                EnsureInRange(key, intValue, minValue, maxValue);
                return intValue.ToString(CultureInfo.InvariantCulture);

            case BackgroundJobSettingDataTypes.Decimal:
                if (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var decimalValue))
                    throw AppErrors.BackgroundJobSettingValueInvalid(key, "sayı olmalıdır (ondalık ayracı nokta).");
                EnsureInRange(key, decimalValue, minValue, maxValue);
                return decimalValue.ToString(CultureInfo.InvariantCulture);

            case BackgroundJobSettingDataTypes.Bool:
                return value.ToLowerInvariant() switch
                {
                    "true" or "1" => "true",
                    "false" or "0" => "false",
                    _ => throw AppErrors.BackgroundJobSettingValueInvalid(key, "true/false olmalıdır.")
                };

            case BackgroundJobSettingDataTypes.String:
                return value;

            default:
                throw AppErrors.BackgroundJobSettingValueInvalid(key, $"tanımdaki veri tipi ({dataType}) desteklenmiyor; {string.Join(", ", DataTypes)} olmalıdır.");
        }
    }

    private static void EnsureInRange(string key, decimal value, string? minValue, string? maxValue)
    {
        if (TryParseBound(minValue) is { } min && value < min)
            throw AppErrors.BackgroundJobSettingValueInvalid(key, $"en az {minValue} olmalıdır.");
        if (TryParseBound(maxValue) is { } max && value > max)
            throw AppErrors.BackgroundJobSettingValueInvalid(key, $"en fazla {maxValue} olmalıdır.");
    }

    private static decimal? TryParseBound(string? bound) =>
        decimal.TryParse(bound, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) ? parsed : null;

    private static string? ResolveEffectiveValue(string? value, string? defaultValue) =>
        NullIfEmpty(value) ?? NullIfEmpty(defaultValue);

    private static string ResolveInputType(string dataType) => dataType switch
    {
        BackgroundJobSettingDataTypes.Int or BackgroundJobSettingDataTypes.Decimal => "number",
        BackgroundJobSettingDataTypes.Bool => "switch",
        _ => "text"
    };

    private static BackgroundJobResponse MapToResponse(BackgroundJob job) =>
        new(
            job.Id,
            job.Code,
            job.Name,
            job.Description,
            BackgroundJobCodes.AppCodeOf(job.Code),
            job.IsEnabled,
            job.IntervalSeconds,
            job.MaxParallelism,
            job.LockTimeoutSeconds,
            job.NextRunDate,
            job.LockedUntil,
            job.LockedBy,
            job.LastRunStartDate,
            job.LastRunEndDate,
            job.LastRunStatus,
            job.LastErrorMessage,
            job.LastDurationMs,
            job.LastProcessedCount,
            job.SettingDefinitions
                .OrderBy(d => d.SortOrder).ThenBy(d => d.Key)
                .Select(MapToSettingResponse)
                .ToList());

    private static BackgroundJobSettingResponse MapToSettingResponse(BackgroundJobSettingDefinition definition)
    {
        var value = definition.Settings.Select(s => s.Value).FirstOrDefault();
        return new BackgroundJobSettingResponse(
            definition.Id, definition.Key, definition.DisplayName, definition.Description, definition.DataType,
            definition.InputType, definition.IsRequired, definition.DefaultValue, definition.MinValue, definition.MaxValue,
            definition.SortOrder, definition.IsActive,
            value, definition.IsActive ? ResolveEffectiveValue(value, definition.DefaultValue) : null);
    }

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? Truncate(string? value, int maxLength) =>
        value is not null && value.Length > maxLength ? value[..maxLength] : value;
}
