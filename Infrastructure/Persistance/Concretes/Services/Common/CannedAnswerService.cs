#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.CannedAnswer;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services.Common;

/// <inheritdoc />
public sealed partial class CannedAnswerService(
    ICannedAnswerRepository cannedAnswerRepository,
    IUserRepository userRepository,
    ISubscriptionOverviewService subscriptionService) : ICannedAnswerService
{
    private const int TitleMaxLength = 100;
    private const int ShortCodeMaxLength = 30;
    private const int ContentMaxLength = 2000;

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    [GeneratedRegex("^[a-z0-9çğıöşü-]+$")]
    private static partial Regex ShortCodePattern();

    /// <inheritdoc />
    public async Task<List<CannedAnswerResponse>> GetListAsync(Guid userId, CannedAnswerListRequest request, CancellationToken cancellationToken = default)
    {
        var appCode = await RequireAppAsync(userId, request.AppCode, cancellationToken);
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        return await cannedAnswerRepository
            .GetWhere(c => c.CompanyId == companyId && c.AppCode == appCode, tracking: false)
            .OrderByDescending(c => c.IsActive)
            .ThenBy(c => c.Title)
            .Select(c => new CannedAnswerResponse(c.Id, c.Title, c.ShortCode, c.Content, c.IsActive, c.CreatedDate, c.UpdatedDate))
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<CannedAnswerResponse> CreateAsync(Guid userId, CreateCannedAnswerRequest request, CancellationToken cancellationToken = default)
    {
        var appCode = await RequireAppAsync(userId, request.AppCode, cancellationToken);
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        var (title, shortCode, content) = Validate(appCode, request.Title, request.ShortCode, request.Content);
        await EnsureShortCodeFreeAsync(companyId, appCode, shortCode, null, cancellationToken);

        var now = DateTime.UtcNow;
        var entity = new CannedAnswer
        {
            Id = Guid.NewGuid(),
            AppCode = appCode,
            CompanyId = companyId,
            Title = title,
            ShortCode = shortCode,
            Content = content,
            IsActive = request.IsActive,
            CreatedDate = now,
            UpdatedDate = now
        };
        await cannedAnswerRepository.AddAsync(entity);
        await cannedAnswerRepository.SaveChangesAsync();
        return ToResponse(entity);
    }

    /// <inheritdoc />
    public async Task<CannedAnswerResponse> UpdateAsync(Guid userId, UpdateCannedAnswerRequest request, CancellationToken cancellationToken = default)
    {
        var entity = await GetOwnedAsync(userId, request.Id, cancellationToken);
        var (title, shortCode, content) = Validate(entity.AppCode, request.Title, request.ShortCode, request.Content);
        await EnsureShortCodeFreeAsync(entity.CompanyId, entity.AppCode, shortCode, entity.Id, cancellationToken);

        entity.Title = title;
        entity.ShortCode = shortCode;
        entity.Content = content;
        entity.IsActive = request.IsActive;
        entity.UpdatedDate = DateTime.UtcNow;
        cannedAnswerRepository.Update(entity);
        await cannedAnswerRepository.SaveChangesAsync();
        return ToResponse(entity);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid userId, CannedAnswerIdRequest request, CancellationToken cancellationToken = default)
    {
        cannedAnswerRepository.Remove(await GetOwnedAsync(userId, request.Id, cancellationToken));
        await cannedAnswerRepository.SaveChangesAsync();
    }

    // ══════════════════════════════════════
    //  Yardımcılar
    // ══════════════════════════════════════

    /// <summary>
    /// Uç bütün uygulamalarda ortaktır; lisans bu yüzden controller'da ([AppAccessRequired]) değil, istekteki uygulamaya göre
    /// burada denetlenir.
    /// </summary>
    private async Task<string> RequireAppAsync(Guid userId, string? appCode, CancellationToken cancellationToken)
    {
        if (appCode is null || !CannedAnswerApps.IsSupported(appCode))
            throw AppErrors.CannedAnswerInvalid("Bu uygulamada hazır cevap kullanılmıyor.");
        if (!await subscriptionService.CanUseAppAsync(userId, appCode, cancellationToken))
            throw AppErrors.AppNotInPlan;
        return appCode;
    }

    private static (string Title, string ShortCode, string Content) Validate(string appCode, string? title, string? shortCode, string? content)
    {
        var t = (title ?? string.Empty).Trim();
        if (t.Length == 0)
            throw AppErrors.CannedAnswerInvalid("Başlık boş olamaz.");
        if (t.Length > TitleMaxLength)
            throw AppErrors.CannedAnswerInvalid($"Başlık en fazla {TitleMaxLength} karakter olabilir.");

        var code = NormalizeShortCode(shortCode);
        if (code.Length == 0)
            throw AppErrors.CannedAnswerInvalid("Kısayol boş olamaz.");
        if (code.Length > ShortCodeMaxLength)
            throw AppErrors.CannedAnswerInvalid($"Kısayol en fazla {ShortCodeMaxLength} karakter olabilir.");
        if (!ShortCodePattern().IsMatch(code))
            throw AppErrors.CannedAnswerInvalid("Kısayolda yalnız harf, rakam ve tire kullanılabilir.");

        var c = (content ?? string.Empty).Trim();
        var minLength = CannedAnswerApps.GetContentMinLength(appCode);
        if (c.Length == 0)
            throw AppErrors.CannedAnswerInvalid("Cevap boş olamaz.");
        if (c.Length < minLength)
            throw AppErrors.CannedAnswerInvalid($"Cevap en az {minLength} karakter olmalı.");
        if (c.Length > ContentMaxLength)
            throw AppErrors.CannedAnswerInvalid($"Cevap en fazla {ContentMaxLength} karakter olabilir.");

        return (t, code, c);
    }

    // "/Kargo " → "kargo"; Türkçe küçük harf (İ → i, I → ı)
    private static string NormalizeShortCode(string? value) =>
        (value ?? string.Empty).Trim().TrimStart('/').Trim().ToLower(Turkish);

    private async Task EnsureShortCodeFreeAsync(Guid companyId, string appCode, string shortCode, Guid? exceptId, CancellationToken cancellationToken)
    {
        var exists = await cannedAnswerRepository
            .GetWhere(c => c.CompanyId == companyId && c.AppCode == appCode && c.ShortCode == shortCode
                && (exceptId == null || c.Id != exceptId), tracking: false)
            .AnyAsync(cancellationToken);
        if (exists)
            throw AppErrors.CannedAnswerShortCodeExists(shortCode);
    }

    private async Task<CannedAnswer> GetOwnedAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        var entity = await cannedAnswerRepository
            .GetWhere(c => c.Id == id && c.CompanyId == companyId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw AppErrors.CannedAnswerNotFound;
        await RequireAppAsync(userId, entity.AppCode, cancellationToken);
        return entity;
    }

    private async Task<Guid> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var companyId = await userRepository
            .GetWhere(u => u.Id == userId, tracking: false)
            .Select(u => u.CompanyId)
            .FirstOrDefaultAsync(cancellationToken);

        return companyId ?? throw AppErrors.CannedAnswerAccessDenied;
    }

    private static CannedAnswerResponse ToResponse(CannedAnswer c) =>
        new(c.Id, c.Title, c.ShortCode, c.Content, c.IsActive, c.CreatedDate, c.UpdatedDate);
}
