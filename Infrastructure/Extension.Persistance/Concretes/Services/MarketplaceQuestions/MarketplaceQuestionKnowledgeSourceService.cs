using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Ai.Application.DTOs.KnowledgeBase;
using Ai.Application.Repositories;
using Ai.Application.Services;
using Ai.Domain.Entities;
using Application.DTOs.Billing;
using Application.DTOs.RoleUser;
using Application.Repositories;
using Application.Services;
using Domain.Exceptions;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Repositories;
using Extension.Application.Services.MarketplaceQuestions;
using Microsoft.EntityFrameworkCore;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions;

/// <summary>
/// Soru &amp; Cevap AI'ının bilgi kaynakları: ortak bilgi bankasında (dbo.KnowledgeBaseEntries) uygulama
/// <see cref="KnowledgeBaseApps.MarketplaceQuestions"/> ile durur. Ekrandan yapılan işlemler istek yapan kullanıcının
/// şirketiyle sınırlıdır; başka şirketin kaydı bulunamadı sayılır. Bu uygulamada genel (şirketsiz) kayıt yalnız platform
/// politikasıdır: bütün şirketlerde geçer, şirket kullanıcısı salt okunur görür. Tip ortak tip listesindendir
/// (dbo.KnowledgeBaseTypes; bütün uygulamaların tipleri ve bu uygulamanın tipleri); talimat ve politika kullanımlı tipteki
/// kayıtlar yalnız Sistem Yöneticisi tarafından eklenir, değiştirilir ve silinir. Pasif tipin kayıtları AI'a verilmez.
/// </summary>
public sealed class MarketplaceQuestionKnowledgeSourceService(
    IKnowledgeBaseEntryRepository knowledgeRepository,
    IKnowledgeBaseTypeRepository typeRepository,
    IMarketplaceQuestionRepository questionRepository,
    IUserRepository userRepository,
    IRoleUserService roleUserService,
    IMarketplaceQuestionAiModelResolver modelResolver,
    IOpenAiClientService openAiClientService,
    IAiCreditService aiCreditService,
    IKnowledgeBaseCopyService copyService,
    IKnowledgeBaseCacheSignal cacheSignal) : IMarketplaceQuestionKnowledgeSourceService
{
    private const string KnowledgeAppCode = KnowledgeBaseApps.MarketplaceQuestions;
    private const int TitleMaxLength = 200;
    private const int ContentMaxLength = KnowledgeBaseApps.MarketplaceQuestionsContentMaxLength;
    private const int ProductCodeMaxLength = 100;
    // Yeni talimat bölümü en sona eklenir; varsayılan bölümler 10'ar arayla sıralanır (araya bölüm eklenebilsin).
    private const int SortOrderStep = 10;
    private const int MaxSortOrder = 99999;

    private const int DefaultLookbackDays = 90;
    private const int MinLookbackDays = 7;
    private const int MaxLookbackDays = 365;
    // İncelenen en fazla cevap ve mesaja giren en fazla farklı cevap; küçük modellerin bağlamını aşmamak için.
    private const int MaxAnswersScanned = 2000;
    private const int MaxSamples = 120;
    private const int MaxSampleChars = 60_000;
    private const int MaxSuggestions = 25;

    /// <inheritdoc />
    public async Task<List<MarketplaceQuestionKnowledgeSourceResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        await EnsureDefaultInstructionsAsync(companyId, cancellationToken);
        return await VisibleEntries(companyId)
            .OrderBy(k => k.KnowledgeType.Usage == MarketplaceQuestionKnowledgeUsages.Policy ? 0
                : k.KnowledgeType.Usage == MarketplaceQuestionKnowledgeUsages.Instruction ? 1 : 2)
            .ThenBy(k => k.SortOrder)
            .ThenByDescending(k => k.IsActive)
            .ThenBy(k => k.Category)
            .ThenBy(k => k.Title)
            .Select(k => new MarketplaceQuestionKnowledgeSourceResponse(
                k.Id, k.Title, k.Content, k.Category ?? MarketplaceQuestionKnowledgeCategories.General, k.ProductCode, k.IsActive,
                k.IsAiSuggested, k.CreatedDate, k.UpdatedDate, k.TypeId, k.KnowledgeType.Name, k.KnowledgeType.Usage, k.SortOrder,
                k.CompanyId == null))
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<MarketplaceQuestionAccessResponse> GetAccessAsync(Guid userId, CancellationToken cancellationToken = default) =>
        new(await roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken));

    /// <inheritdoc />
    public async Task<MarketplaceQuestionKnowledgeSourceResponse> CreateAsync(Guid userId, CreateMarketplaceQuestionKnowledgeSourceRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        var type = request.TypeId is { } typeId
            ? await GetSelectableTypeAsync(typeId, cancellationToken)
            : await GetSystemTypeAsync(MarketplaceQuestionKnowledgeUsages.Knowledge, cancellationToken);
        if (IsSystemAdminOnly(type.Usage))
            await EnsureSystemAdminAsync(userId, cancellationToken);
        var (title, content, category, productCode) = Validate(type.Usage, request.Title, request.Content, request.Category, request.ProductCode);
        ValidateSortOrder(request.SortOrder);

        // Politika bütün şirketlerde geçer: kayıt genel olur.
        Guid? ownerCompanyId = type.Usage == MarketplaceQuestionKnowledgeUsages.Policy ? null : companyId;
        var now = DateTime.UtcNow;
        var entity = new KnowledgeBaseEntry
        {
            Id = Guid.NewGuid(),
            AppCode = KnowledgeAppCode,
            CompanyId = ownerCompanyId,
            TypeId = type.Id,
            SortOrder = request.SortOrder ?? await NextSortOrderAsync(ownerCompanyId, type.Usage, cancellationToken),
            Title = title,
            Content = content,
            Category = category,
            ProductCode = productCode,
            IsActive = request.IsActive,
            CreatedDate = now,
            UpdatedDate = now
        };
        await knowledgeRepository.AddAsync(entity);
        // "Diğer uygulamalara da ekle": kopyalar aynı kayıtta yazılır; öteki uygulamaların AI önbelleği yenilenir.
        var copiedApps = await copyService.AddCopiesAsync(userId, entity, type, request.CopyToAppCodes, cancellationToken);
        await knowledgeRepository.SaveChangesAsync();
        if (copiedApps.Count > 0)
            cacheSignal.Changed();
        return ToResponse(entity, type);
    }

    /// <inheritdoc />
    public async Task<MarketplaceQuestionKnowledgeSourceResponse> UpdateAsync(Guid userId, UpdateMarketplaceQuestionKnowledgeSourceRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var entity = await GetVisibleAsync(userId, request.Id, cancellationToken);
        var currentType = entity.KnowledgeType;
        // Tip değişmiyorsa (pasif olsa da) kayıt düzenlenebilir; yeni tip aktif olmalı.
        var type = request.TypeId is { } typeId && typeId != entity.TypeId
            ? await GetSelectableTypeAsync(typeId, cancellationToken)
            : currentType;
        // Talimat / politikayı değiştirmek ya da bir kaydı talimata çevirmek / talimattan çıkarmak yalnız Sistem Yöneticisi.
        if (IsSystemAdminOnly(type.Usage) || IsSystemAdminOnly(currentType.Usage))
            await EnsureSystemAdminAsync(userId, cancellationToken);
        // Genel kayıt politikadır, şirket kaydı politika olamaz: kapsam değişmediği için kullanım da o sınırda kalır.
        if ((type.Usage == MarketplaceQuestionKnowledgeUsages.Policy) != (entity.CompanyId is null))
            throw AppErrors.MarketplaceQuestionInvalidRequest(entity.CompanyId is null
                ? "Politika başka kullanıma çevrilemez; yeni kayıt olarak ekleyin."
                : "Politika bütün şirketlerde geçer; şirket kaydı politikaya çevrilemez.");
        var (title, content, category, productCode) = Validate(type.Usage, request.Title, request.Content, request.Category, request.ProductCode);
        ValidateSortOrder(request.SortOrder);

        entity.TypeId = type.Id;
        entity.KnowledgeType = type;
        entity.SortOrder = request.SortOrder ?? entity.SortOrder;
        entity.Title = title;
        entity.Content = content;
        entity.Category = category;
        entity.ProductCode = productCode;
        entity.IsActive = request.IsActive;
        entity.UpdatedDate = DateTime.UtcNow;
        await knowledgeRepository.SaveChangesAsync();
        return ToResponse(entity, type);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid userId, MarketplaceQuestionKnowledgeSourceIdRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var entity = await GetVisibleAsync(userId, request.Id, cancellationToken);
        if (entity.CompanyId is null || IsSystemAdminOnly(entity.KnowledgeType.Usage))
            await EnsureSystemAdminAsync(userId, cancellationToken);
        knowledgeRepository.Remove(entity);
        await knowledgeRepository.SaveChangesAsync();
    }

    /// <inheritdoc />
    public async Task<GenerateMarketplaceQuestionKnowledgeResponse> GenerateAsync(Guid userId, GenerateMarketplaceQuestionKnowledgeRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);

        var lookbackDays = request.LookbackDays ?? DefaultLookbackDays;
        if (lookbackDays < MinLookbackDays || lookbackDays > MaxLookbackDays)
            throw AppErrors.MarketplaceQuestionInvalidRequest($"İncelenecek süre {MinLookbackDays}-{MaxLookbackDays} gün olmalıdır.");

        var samples = await GetSamplesAsync(companyId, DateTime.UtcNow.AddDays(-lookbackDays), cancellationToken);
        if (samples.Count == 0)
            throw AppErrors.MarketplaceQuestionInvalidRequest($"Son {lookbackDays} günde cevaplanmış soru yok; daha uzun bir süre seçin.");

        await aiCreditService.EnsureCreditAsync(companyId, AppCodes.MarketplaceQuestions, cancellationToken);

        // Talimat bölümleri öneri üretimine girmez; yalnız bilgiler tekrar önerilmesin diye verilir.
        var existing = await CompanyEntries(companyId)
            .Where(k => k.KnowledgeType.Usage == MarketplaceQuestionKnowledgeUsages.Knowledge)
            .Select(k => new { k.Title, k.Content })
            .ToListAsync(cancellationToken);

        var model = await modelResolver.ResolveAsync(companyId, cancellationToken: cancellationToken);
        var knowledgeType = await GetSystemTypeAsync(MarketplaceQuestionKnowledgeUsages.Knowledge, cancellationToken);
        var result = await openAiClientService.SendChatCompletionAsync(
            MarketplaceQuestionKnowledgePromptBuilder.Instructions,
            [new OpenAiInputItem
            {
                Role = "user",
                Content = MarketplaceQuestionKnowledgePromptBuilder.BuildMessage(existing.Select(e => $"{e.Title}: {e.Content}").ToList(), samples)
            }],
            tools: null,
            logContext: new AiRequestLogContext(companyId, userId, AssistantId: model.AssistantId, Provider: model.ProviderName,
                Source: AiRequestSources.MarketplaceQuestionKnowledge),
            modelCandidates: model.ModelCodes,
            aiProviderId: model.ProviderId,
            cancellationToken: cancellationToken);

        if (!result.Success || string.IsNullOrWhiteSpace(result.Response))
            throw AppErrors.MarketplaceQuestionKnowledgeGenerateFailed(result.Error ?? "model boş cevap döndü.");

        var suggestions = MarketplaceQuestionKnowledgePromptBuilder.Parse(result.Response);
        if (suggestions.Count == 0 && !result.Response.Contains("\"items\"", StringComparison.Ordinal))
            throw AppErrors.MarketplaceQuestionKnowledgeGenerateFailed("model beklenen biçimde cevap vermedi; tekrar deneyin ya da başka model seçin.");

        // Var olanla aynı başlık / içerik tekrar eklenmez; ürün kodu yalnız incelenen cevaplarda geçiyorsa kabul edilir.
        var seen = existing.SelectMany(e => new[] { Normalize(e.Title), Normalize(e.Content) }).ToHashSet();
        var knownCodes = samples.Where(s => s.ProductCode != null).Select(s => s.ProductCode!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var now = DateTime.UtcNow;
        var created = new List<KnowledgeBaseEntry>();
        foreach (var s in suggestions.Take(MaxSuggestions))
        {
            var title = Truncate(s.Title, TitleMaxLength);
            var content = Truncate(s.Content, ContentMaxLength);
            if (!seen.Add(Normalize(title)) || !seen.Add(Normalize(content)))
                continue;

            created.Add(new KnowledgeBaseEntry
            {
                Id = Guid.NewGuid(),
                AppCode = KnowledgeAppCode,
                CompanyId = companyId,
                TypeId = knowledgeType.Id,
                Title = title,
                Content = content,
                Category = MarketplaceQuestionKnowledgeCategories.All.Contains(s.Category) ? s.Category : MarketplaceQuestionKnowledgeCategories.General,
                ProductCode = s.ProductCode is { Length: > 0 } code && knownCodes.Contains(code) ? code : null,
                IsActive = false,
                IsAiSuggested = true,
                CreatedDate = now,
                UpdatedDate = now
            });
        }

        if (created.Count > 0)
        {
            await knowledgeRepository.AddRangeAsync(created);
            await knowledgeRepository.SaveChangesAsync();
        }

        return new GenerateMarketplaceQuestionKnowledgeResponse(
            samples.Sum(s => s.Count),
            created.Select(k => ToResponse(k, knowledgeType)).ToList(),
            result.Model);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetActiveForPromptAsync(Guid companyId, string? productCode, CancellationToken cancellationToken = default)
    {
        var code = string.IsNullOrWhiteSpace(productCode) ? null : productCode.Trim();
        return await CompanyEntries(companyId)
            .Where(k => k.IsActive && k.KnowledgeType.IsActive
                && k.KnowledgeType.Usage == MarketplaceQuestionKnowledgeUsages.Knowledge
                && (k.ProductCode == null || k.ProductCode == code))
            .OrderBy(k => k.ProductCode == null ? 0 : 1)
            .ThenBy(k => k.Category)
            .Select(k => k.Title + ": " + k.Content)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<MarketplaceQuestionInstructionSection>> GetActiveInstructionsAsync(Guid companyId, CancellationToken cancellationToken = default) =>
        await CompanyEntries(companyId)
            .Where(k => k.IsActive && k.KnowledgeType.IsActive
                && k.KnowledgeType.Usage == MarketplaceQuestionKnowledgeUsages.Instruction)
            .OrderBy(k => k.SortOrder)
            .ThenBy(k => k.CreatedDate)
            .Select(k => new MarketplaceQuestionInstructionSection(k.Title, k.Content))
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<MarketplaceQuestionInstructionSection>> GetActivePoliciesAsync(CancellationToken cancellationToken = default) =>
        await knowledgeRepository
            .GetWhere(k => k.AppCode == KnowledgeAppCode && k.CompanyId == null && k.IsActive && k.KnowledgeType.IsActive
                && k.KnowledgeType.Usage == MarketplaceQuestionKnowledgeUsages.Policy, tracking: false)
            .OrderBy(k => k.SortOrder)
            .ThenBy(k => k.CreatedDate)
            .Select(k => new MarketplaceQuestionInstructionSection(k.Title, k.Content))
            .ToListAsync(cancellationToken);

    /// <summary>Şirketin bu uygulamadaki kayıtları (salt okunur sorgu).</summary>
    private IQueryable<KnowledgeBaseEntry> CompanyEntries(Guid companyId) =>
        knowledgeRepository.GetWhere(k => k.AppCode == KnowledgeAppCode && k.CompanyId == companyId, tracking: false);

    /// <summary>Ekranda görünen kayıtlar: şirketin kayıtları ve bu uygulamanın platform politikaları (salt okunur sorgu).</summary>
    private IQueryable<KnowledgeBaseEntry> VisibleEntries(Guid companyId) =>
        knowledgeRepository.GetWhere(k => k.AppCode == KnowledgeAppCode
            && (k.CompanyId == companyId || (k.CompanyId == null && k.KnowledgeType.Usage == MarketplaceQuestionKnowledgeUsages.Policy)),
            tracking: false);

    /// <summary>Talimat ve politika kayıtlarını yalnız Sistem Yöneticisi ekler, değiştirir, siler.</summary>
    private static bool IsSystemAdminOnly(string usage) =>
        usage is MarketplaceQuestionKnowledgeUsages.Instruction or MarketplaceQuestionKnowledgeUsages.Policy;

    /// <summary>
    /// Şirketin hiç talimat kaydı yoksa varsayılan bölümleri aktif kayıt olarak ekler (ekranda görünsün, düzenlenebilsin).
    /// Tüm bölümler silinirse bir sonraki açılışta yeniden eklenir; pasife alınanlar korunur.
    /// </summary>
    private async Task EnsureDefaultInstructionsAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var hasAny = await CompanyEntries(companyId)
            .AnyAsync(k => k.KnowledgeType.Usage == MarketplaceQuestionKnowledgeUsages.Instruction, cancellationToken);
        if (hasAny)
            return;

        var instructionType = await GetSystemTypeAsync(MarketplaceQuestionKnowledgeUsages.Instruction, cancellationToken);
        var now = DateTime.UtcNow;
        var sections = MarketplaceQuestionAiPromptBuilder.DefaultInstructionSections
            .Select((s, i) => new KnowledgeBaseEntry
            {
                Id = Guid.NewGuid(),
                AppCode = KnowledgeAppCode,
                CompanyId = companyId,
                TypeId = instructionType.Id,
                SortOrder = (i + 1) * SortOrderStep,
                Title = s.Title,
                Content = s.Content,
                Category = MarketplaceQuestionKnowledgeCategories.General,
                IsActive = true,
                CreatedDate = now,
                UpdatedDate = now
            })
            .ToList();
        await knowledgeRepository.AddRangeAsync(sections);
        await knowledgeRepository.SaveChangesAsync();
    }

    private async Task EnsureSystemAdminAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (!await roleUserService.IsInRoleAsync(userId, RoleNames.SystemAdmin, cancellationToken))
            throw AppErrors.SystemAdminRequired;
    }

    private async Task<int> NextSortOrderAsync(Guid? companyId, string usage, CancellationToken cancellationToken)
    {
        var max = await knowledgeRepository
            .GetWhere(k => k.AppCode == KnowledgeAppCode && k.CompanyId == companyId && k.KnowledgeType.Usage == usage, tracking: false)
            .MaxAsync(k => (int?)k.SortOrder, cancellationToken);
        return Math.Min((max ?? 0) + SortOrderStep, MaxSortOrder);
    }

    private static void ValidateSortOrder(int? sortOrder)
    {
        if (sortOrder is < 0 or > MaxSortOrder)
            throw AppErrors.MarketplaceQuestionInvalidRequest($"Sıra 0 ile {MaxSortOrder} arasında olmalıdır.");
    }

    /// <summary>Kayda seçilebilecek tip: var, aktif ve bu uygulamada geçerli (bütün uygulamaların ya da bu uygulamanın tipi) olmalı.</summary>
    private async Task<KnowledgeBaseType> GetSelectableTypeAsync(Guid typeId, CancellationToken cancellationToken) =>
        await typeRepository
            .GetWhere(t => t.Id == typeId && t.IsActive && (t.AppCode == null || t.AppCode == KnowledgeAppCode))
            .FirstOrDefaultAsync(cancellationToken)
        ?? throw AppErrors.MarketplaceQuestionInvalidRequest("Geçerli (aktif) bir bilgi kaynağı tipi seçin.");

    /// <summary>Kullanımın ortak sistem tipi (Bilgi / Talimat; bilgi bankası migration'ı ile gelir).</summary>
    private async Task<KnowledgeBaseType> GetSystemTypeAsync(string usage, CancellationToken cancellationToken) =>
        await typeRepository
            .GetWhere(t => t.IsSystem && t.Usage == usage && t.AppCode == null)
            .OrderBy(t => t.SortOrder)
            .FirstOrDefaultAsync(cancellationToken)
        ?? throw AppErrors.MarketplaceQuestionInvalidRequest("Bilgi bankası tipleri tanımlı değil (migration çalıştırılmamış).");

    /// <summary>
    /// Şirketin dönemdeki reddedilmemiş cevapları; aynı metinli cevaplar tek örnekte toplanır (kalıp cevaplar mesajı
    /// şişirmesin), en sık ve en yeni olanlar önce.
    /// </summary>
    private async Task<IReadOnlyList<MarketplaceQuestionKnowledgeSample>> GetSamplesAsync(Guid companyId, DateTime since, CancellationToken cancellationToken)
    {
        var rows = await questionRepository
            .GetWhere(q => q.CompanyId == companyId && q.QuestionDate >= since, tracking: false)
            .SelectMany(q => q.Answers
                .Where(a => !a.IsRejected)
                .Select(a => new { q.ProductCode, q.QuestionText, a.AnswerText, Date = a.AnswerDate ?? a.CreatedDate }))
            .OrderByDescending(x => x.Date)
            .Take(MaxAnswersScanned)
            .ToListAsync(cancellationToken);

        var samples = new List<MarketplaceQuestionKnowledgeSample>();
        var totalChars = 0;
        foreach (var group in rows
            .Where(r => !string.IsNullOrWhiteSpace(r.AnswerText))
            .GroupBy(r => Normalize(r.AnswerText))
            .OrderByDescending(g => g.Count())
            .ThenByDescending(g => g.Max(x => x.Date))
            .Take(MaxSamples))
        {
            var first = group.First();
            totalChars += first.QuestionText.Length + first.AnswerText.Length;
            if (totalChars > MaxSampleChars && samples.Count > 0)
                break;

            var codes = group.Select(x => x.ProductCode).Distinct().ToList();
            samples.Add(new MarketplaceQuestionKnowledgeSample(codes.Count == 1 ? codes[0] : null, first.QuestionText, first.AnswerText, group.Count()));
        }

        return samples;
    }

    /// <summary>Talimat bölümünde ve politikada konu ve ürün kodu yoktur (konu general sayılır).</summary>
    private static (string Title, string Content, string Category, string? ProductCode) Validate(string usage, string? title, string? content, string? category, string? productCode)
    {
        var isInstruction = usage != MarketplaceQuestionKnowledgeUsages.Knowledge;
        var t = title?.Trim();
        var c = content?.Trim();
        var cat = isInstruction ? MarketplaceQuestionKnowledgeCategories.General : category?.Trim().ToLowerInvariant();
        var code = isInstruction || string.IsNullOrWhiteSpace(productCode) ? null : productCode.Trim();

        if (string.IsNullOrEmpty(t) || t.Length > TitleMaxLength)
            throw AppErrors.MarketplaceQuestionInvalidRequest($"Başlık zorunludur ve en fazla {TitleMaxLength} karakter olabilir.");
        if (string.IsNullOrEmpty(c) || c.Length > ContentMaxLength)
            throw AppErrors.MarketplaceQuestionInvalidRequest($"Bilgi metni zorunludur ve en fazla {ContentMaxLength} karakter olabilir.");
        if (cat is null || !MarketplaceQuestionKnowledgeCategories.All.Contains(cat))
            throw AppErrors.MarketplaceQuestionInvalidRequest("Geçerli bir konu seçin.");
        if (code?.Length > ProductCodeMaxLength)
            throw AppErrors.MarketplaceQuestionInvalidRequest($"Ürün kodu en fazla {ProductCodeMaxLength} karakter olabilir.");

        return (t, c, cat, code);
    }

    /// <summary>Kullanıcının görebildiği kayıt: kendi şirketininki ya da platform politikası; başkasınınki bulunamadı sayılır.</summary>
    private async Task<KnowledgeBaseEntry> GetVisibleAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        return await knowledgeRepository
            .GetWhere(k => k.Id == id && k.AppCode == KnowledgeAppCode
                && (k.CompanyId == companyId || (k.CompanyId == null && k.KnowledgeType.Usage == MarketplaceQuestionKnowledgeUsages.Policy)))
            .Include(k => k.KnowledgeType)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw AppErrors.MarketplaceQuestionKnowledgeNotFound;
    }

    private async Task<Guid> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var companyId = await userRepository
            .GetWhere(u => u.Id == userId, tracking: false)
            .Select(u => u.CompanyId)
            .FirstOrDefaultAsync(cancellationToken);

        return companyId ?? throw AppErrors.MarketplaceQuestionAccessDenied;
    }

    private static MarketplaceQuestionKnowledgeSourceResponse ToResponse(KnowledgeBaseEntry k, KnowledgeBaseType type) =>
        new(k.Id, k.Title, k.Content, k.Category ?? MarketplaceQuestionKnowledgeCategories.General, k.ProductCode, k.IsActive,
            k.IsAiSuggested, k.CreatedDate, k.UpdatedDate, type.Id, type.Name, type.Usage, k.SortOrder, k.CompanyId is null);

    private static string Normalize(string value) =>
        string.Join(' ', value.ToLowerInvariant().Split([' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries));

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
