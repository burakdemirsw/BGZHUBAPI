#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Application.Repositories;
using Domain.Exceptions;
using Extension.Application.DTOs.MarketplaceQuestions;
using Extension.Application.Repositories;
using Extension.Application.Services.MarketplaceQuestions;
using Extension.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Extension.Persistance.Concretes.Services.MarketplaceQuestions;

/// <summary>
/// Soru &amp; Cevap Merkezi'nin hazır cevapları (dbo.MarketplaceQuestionCannedAnswers). Şirketin ortak listesidir;
/// şirketteki her kullanıcı ekler, düzenler ve siler. Başka şirketin kaydı bulunamadı sayılır.
/// </summary>
public sealed partial class MarketplaceQuestionCannedAnswerService(
    IMarketplaceQuestionCannedAnswerRepository cannedAnswerRepository,
    IUserRepository userRepository) : IMarketplaceQuestionCannedAnswerService
{
    private const int TitleMaxLength = 100;
    private const int ShortCodeMaxLength = 30;
    // Pazaryerlerinin kabul ettiği cevap uzunluğu
    private const int ContentMinLength = 10;
    private const int ContentMaxLength = 2000;

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    [GeneratedRegex("^[a-z0-9çğıöşü-]+$")]
    private static partial Regex ShortCodePattern();

    /// <inheritdoc />
    public async Task<List<MarketplaceQuestionCannedAnswerResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        return await cannedAnswerRepository
            .GetWhere(c => c.CompanyId == companyId, tracking: false)
            .OrderByDescending(c => c.IsActive)
            .ThenBy(c => c.Title)
            .Select(c => new MarketplaceQuestionCannedAnswerResponse(
                c.Id, c.Title, c.ShortCode, c.Content, c.IsActive, c.CreatedDate, c.UpdatedDate))
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<MarketplaceQuestionCannedAnswerResponse> CreateAsync(Guid userId, CreateMarketplaceQuestionCannedAnswerRequest request, CancellationToken cancellationToken = default)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        var (title, shortCode, content) = Validate(request.Title, request.ShortCode, request.Content);
        await EnsureShortCodeFreeAsync(companyId, shortCode, null, cancellationToken);

        var now = DateTime.UtcNow;
        var entity = new MarketplaceQuestionCannedAnswer
        {
            Id = Guid.NewGuid(),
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
    public async Task<MarketplaceQuestionCannedAnswerResponse> UpdateAsync(Guid userId, UpdateMarketplaceQuestionCannedAnswerRequest request, CancellationToken cancellationToken = default)
    {
        var entity = await GetOwnedAsync(userId, request.Id, cancellationToken);
        var (title, shortCode, content) = Validate(request.Title, request.ShortCode, request.Content);
        await EnsureShortCodeFreeAsync(entity.CompanyId, shortCode, entity.Id, cancellationToken);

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
    public async Task DeleteAsync(Guid userId, MarketplaceQuestionCannedAnswerIdRequest request, CancellationToken cancellationToken = default)
    {
        var entity = await GetOwnedAsync(userId, request.Id, cancellationToken);
        cannedAnswerRepository.Remove(entity);
        await cannedAnswerRepository.SaveChangesAsync();
    }

    // ══════════════════════════════════════
    //  Yardımcılar
    // ══════════════════════════════════════

    private static (string Title, string ShortCode, string Content) Validate(string? title, string? shortCode, string? content)
    {
        var t = (title ?? string.Empty).Trim();
        if (t.Length == 0)
            throw AppErrors.MarketplaceQuestionCannedAnswerInvalid("Başlık boş olamaz.");
        if (t.Length > TitleMaxLength)
            throw AppErrors.MarketplaceQuestionCannedAnswerInvalid($"Başlık en fazla {TitleMaxLength} karakter olabilir.");

        var code = NormalizeShortCode(shortCode);
        if (code.Length == 0)
            throw AppErrors.MarketplaceQuestionCannedAnswerInvalid("Kısayol boş olamaz.");
        if (code.Length > ShortCodeMaxLength)
            throw AppErrors.MarketplaceQuestionCannedAnswerInvalid($"Kısayol en fazla {ShortCodeMaxLength} karakter olabilir.");
        if (!ShortCodePattern().IsMatch(code))
            throw AppErrors.MarketplaceQuestionCannedAnswerInvalid("Kısayolda yalnız harf, rakam ve tire kullanılabilir.");

        var c = (content ?? string.Empty).Trim();
        if (c.Length < ContentMinLength || c.Length > ContentMaxLength)
            throw AppErrors.MarketplaceQuestionCannedAnswerInvalid($"Cevap {ContentMinLength}-{ContentMaxLength} karakter olmalı.");

        return (t, code, c);
    }

    // "/Kargo " → "kargo"; Türkçe küçük harf (İ → i, I → ı)
    private static string NormalizeShortCode(string? value) =>
        (value ?? string.Empty).Trim().TrimStart('/').Trim().ToLower(Turkish);

    private async Task EnsureShortCodeFreeAsync(Guid companyId, string shortCode, Guid? exceptId, CancellationToken cancellationToken)
    {
        var exists = await cannedAnswerRepository
            .GetWhere(c => c.CompanyId == companyId && c.ShortCode == shortCode && (exceptId == null || c.Id != exceptId), tracking: false)
            .AnyAsync(cancellationToken);
        if (exists)
            throw AppErrors.MarketplaceQuestionCannedAnswerShortCodeExists(shortCode);
    }

    private async Task<MarketplaceQuestionCannedAnswer> GetOwnedAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        var companyId = await GetCompanyIdAsync(userId, cancellationToken);
        return await cannedAnswerRepository
            .GetWhere(c => c.Id == id && c.CompanyId == companyId)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw AppErrors.MarketplaceQuestionCannedAnswerNotFound;
    }

    private async Task<Guid> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var companyId = await userRepository
            .GetWhere(u => u.Id == userId, tracking: false)
            .Select(u => u.CompanyId)
            .FirstOrDefaultAsync(cancellationToken);

        return companyId ?? throw AppErrors.MarketplaceQuestionAccessDenied;
    }

    private static MarketplaceQuestionCannedAnswerResponse ToResponse(MarketplaceQuestionCannedAnswer c) =>
        new(c.Id, c.Title, c.ShortCode, c.Content, c.IsActive, c.CreatedDate, c.UpdatedDate);
}
