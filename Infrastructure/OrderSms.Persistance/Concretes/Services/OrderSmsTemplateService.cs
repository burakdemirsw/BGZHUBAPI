using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using OrderSms.Application.DTOs;
using OrderSms.Application.Repositories;
using OrderSms.Application.Services;
using OrderSms.Domain.Entities;
using OrderSms.Domain.Exceptions;
using OrderSms.Persistance.Concretes.Services.Common;

namespace OrderSms.Persistance.Concretes.Services;

/// <inheritdoc />
public sealed class OrderSmsTemplateService(
    IOrderSmsReferenceRepository referenceRepository,
    IOrderSmsRepository<OrderSmsProviderStatus> statusRepository,
    IOrderSmsRepository<OrderSmsTemplate> templateRepository,
    IOrderSmsRepository<OrderSmsSetting> settingRepository) : IOrderSmsTemplateService
{
    /// <inheritdoc />
    public async Task<OrderSmsTemplatesResponse> GetAllAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var source = await referenceRepository.GetSelectedSourceAsync(settingRepository, companyId, cancellationToken);
        return await BuildResponseAsync(source, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<OrderSmsTemplateResponse> SaveAsync(Guid userId, SaveOrderSmsTemplateRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var source = await referenceRepository.GetSelectedSourceAsync(settingRepository, companyId, cancellationToken)
                     ?? throw OrderSmsErrors.SourceNotSelected;

        var statuses = await LoadStatusesAsync(source.ProviderCode, cancellationToken);
        var code = NormalizeCode(request.StatusCode);
        var status = statuses.GetValueOrDefault(code) ?? throw OrderSmsErrors.StatusNotFound(code);
        var text = ValidateText(request.Template, required: true)!;

        var template = await templateRepository
            .GetWhere(t => t.SourceCompanyExtensionId == source.CompanyExtensionId && t.ProviderStatusCode == code)
            .FirstOrDefaultAsync(cancellationToken);

        var now = DateTime.UtcNow;
        if (template is null)
        {
            template = NewTemplate(companyId, source.CompanyExtensionId, code, userId, now);
            await templateRepository.AddAsync(template);
        }

        template.Template = text;
        template.IsActive = request.IsActive;
        template.LastUpdatedUserId = userId;
        template.UpdatedDate = now;
        await templateRepository.SaveChangesAsync();

        return ToResponse(status, template);
    }

    /// <inheritdoc />
    public async Task<OrderSmsTemplatesResponse> SaveAllAsync(Guid userId, SaveAllOrderSmsTemplatesRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var companyId = await referenceRepository.ResolveCompanyIdAsync(userId, cancellationToken);
        var source = await referenceRepository.GetSelectedSourceAsync(settingRepository, companyId, cancellationToken)
                     ?? throw OrderSmsErrors.SourceNotSelected;

        var statuses = await LoadStatusesAsync(source.ProviderCode, cancellationToken);

        // Önce hepsi doğrulanır: geçersiz bir satır varsa hiçbiri kaydedilmez. Aynı durum iki kez gelirse sonuncusu geçerlidir.
        var items = new Dictionary<string, (string? Text, bool IsActive)>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in request.Templates ?? [])
        {
            var code = NormalizeCode(item.StatusCode);
            if (!statuses.ContainsKey(code))
                throw OrderSmsErrors.StatusNotFound(code);
            items[code] = (ValidateText(item.Template, required: item.IsActive), item.IsActive);
        }

        var existing = await templateRepository
            .GetWhere(t => t.SourceCompanyExtensionId == source.CompanyExtensionId)
            .ToDictionaryAsync(t => t.ProviderStatusCode, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var now = DateTime.UtcNow;
        foreach (var (code, (text, isActive)) in items)
        {
            if (!existing.TryGetValue(code, out var template))
            {
                // Kapalı ve metni boş durum için satır açılmaz; önerilen metin göstermeye devam eder.
                if (text is null)
                    continue;

                template = NewTemplate(companyId, source.CompanyExtensionId, code, userId, now);
                await templateRepository.AddAsync(template);
            }

            if (text is not null)
                template.Template = text;
            template.IsActive = isActive;
            template.LastUpdatedUserId = userId;
            template.UpdatedDate = now;
        }

        await templateRepository.SaveChangesAsync();
        return await BuildResponseAsync(source, cancellationToken);
    }

    private async Task<OrderSmsTemplatesResponse> BuildResponseAsync(OrderSmsSelectedSource? source, CancellationToken cancellationToken)
    {
        if (source is null)
            return new OrderSmsTemplatesResponse(null, null, null, [], OrderSmsMessageRenderer.Placeholders.ToList(), OrderSmsMessageRenderer.MaxLength);

        var statuses = await LoadStatusesAsync(source.ProviderCode, cancellationToken);
        var templates = await templateRepository
            .GetWhere(t => t.SourceCompanyExtensionId == source.CompanyExtensionId, tracking: false)
            .ToDictionaryAsync(t => t.ProviderStatusCode, StringComparer.OrdinalIgnoreCase, cancellationToken);

        return new OrderSmsTemplatesResponse(
            source.CompanyExtensionId,
            source.Name,
            source.ProviderCode,
            statuses.Values
                .OrderBy(s => s.SortOrder)
                .ThenBy(s => int.TryParse(s.StatusCode, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : int.MaxValue)
                .Select(s => ToResponse(s, templates.GetValueOrDefault(s.StatusCode)))
                .ToList(),
            OrderSmsMessageRenderer.Placeholders.ToList(),
            OrderSmsMessageRenderer.MaxLength);
    }

    /// <summary>Sağlayıcının aktif durumları (durum kodu → durum).</summary>
    private Task<Dictionary<string, OrderSmsProviderStatus>> LoadStatusesAsync(string providerCode, CancellationToken cancellationToken)
        => statusRepository
            .GetWhere(s => s.ProviderCode == providerCode && s.IsActive, tracking: false)
            .ToDictionaryAsync(s => s.StatusCode, StringComparer.OrdinalIgnoreCase, cancellationToken);

    private static string NormalizeCode(string? code) => code?.Trim() ?? string.Empty;

    /// <summary>Metni kırpar ve doğrular; boşsa (zorunlu değilse) null döner.</summary>
    private static string? ValidateText(string? template, bool required)
    {
        var text = template?.Trim();
        if (string.IsNullOrEmpty(text))
            return required ? throw OrderSmsErrors.TemplateRequired : null;
        if (text.Length > OrderSmsMessageRenderer.MaxLength)
            throw OrderSmsErrors.TemplateTooLong(OrderSmsMessageRenderer.MaxLength);
        return text;
    }

    private static OrderSmsTemplate NewTemplate(Guid companyId, Guid sourceId, string statusCode, Guid userId, DateTime now) => new()
    {
        Id = Guid.NewGuid(),
        CompanyId = companyId,
        SourceCompanyExtensionId = sourceId,
        ProviderStatusCode = statusCode,
        CreatedUserId = userId,
        CreatedDate = now,
    };

    private static OrderSmsTemplateResponse ToResponse(OrderSmsProviderStatus status, OrderSmsTemplate? template)
    {
        // Şirket metin yazmadıysa önerilen metin kapalı olarak gösterilir: uygulama açılınca istenmeyen SMS gitmesin.
        var text = template?.Template ?? status.DefaultTemplate;
        return new OrderSmsTemplateResponse(
            status.StatusCode,
            status.StatusName,
            status.Description,
            text,
            template?.IsActive ?? false,
            template is not null,
            OrderSmsMessageRenderer.RequiresTracking(text),
            status.MaxOrderAgeHours);
    }
}
