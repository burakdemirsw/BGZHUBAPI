#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Mailing;
using Application.DTOs.MailSetting;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Persistance.Context;

namespace Persistance.Concretes.Services.Mailing
{
    /// <inheritdoc />
    internal sealed class MailTemplateService(
        AIMessageDbContext context,
        MailRenderer renderer,
        IMailSettingService mailSettingService,
        IOptions<MailingOptions> options) : IMailTemplateService
    {
        /// <inheritdoc />
        public async Task<List<MailTemplateResponse>> GetListAsync(CancellationToken cancellationToken = default)
        {
            var rows = await context.MailTemplates.AsNoTracking().ToListAsync(cancellationToken);
            var result = MailTemplateCatalog.All.Select(d => ToResponse(d, rows.FirstOrDefault(r => r.Code == d.Code))).ToList();
            result.AddRange(rows.Where(r => r.Code is null).OrderBy(r => r.Name).Select(r => new MailTemplateResponse(
                r.Id, null, r.Name, r.Category, ToContent(r), r.IsActive, false, null, false, MailTemplateCatalog.CommonVariables, r.UpdatedDate)));
            return result;
        }

        /// <inheritdoc />
        public async Task<MailTemplateResponse> GetByCodeAsync(string code, CancellationToken cancellationToken = default)
        {
            var definition = MailTemplateCatalog.Find(code) ?? throw AppErrors.MailTemplateNotFound;
            var row = await context.MailTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Code == definition.Code, cancellationToken);
            return ToResponse(definition, row);
        }

        /// <inheritdoc />
        public async Task SaveAsync(SaveMailTemplateRequest request, CancellationToken cancellationToken = default)
        {
            var definition = request.Code is null ? null : MailTemplateCatalog.Find(request.Code) ?? throw AppErrors.MailTemplateNotFound;
            var content = MailContentRules.Normalize(request.Content, definition?.Variables ?? MailTemplateCatalog.CommonVariables);
            // Hazır şablonun adı ve türü değişmez: tür, mailin listeden çıkanlara gidip gitmeyeceğini belirler
            var name = definition?.Name ?? MailContentRules.NormalizeName(request.Name);
            var category = definition?.Category ?? request.Category;
            if (!MailCategories.IsValid(category))
                throw AppErrors.MailCategoryInvalid;

            var now = DateTime.UtcNow;
            var template = await FindRowAsync(request, definition, cancellationToken);
            if (template is null)
            {
                template = new MailTemplate { Id = Guid.NewGuid(), Code = definition?.Code, CreatedDate = now };
                context.MailTemplates.Add(template);
            }

            template.Name = name;
            template.Category = category;
            template.Subject = content.Subject;
            template.Heading = content.Heading;
            template.Body = content.Body;
            template.ImageUrl = content.ImageUrl;
            template.ButtonText = content.ButtonText;
            template.ButtonUrl = content.ButtonUrl;
            template.IsActive = request.IsActive;
            template.UpdatedDate = now;
            await context.SaveChangesAsync(cancellationToken);
        }

        /// <inheritdoc />
        public async Task RemoveAsync(RemoveMailTemplateRequest request, CancellationToken cancellationToken = default)
        {
            var rows = request.Code is { } code
                ? context.MailTemplates.Where(t => t.Code == code)
                : context.MailTemplates.Where(t => t.Id == request.Id && t.Code == null);
            if (await rows.ExecuteDeleteAsync(cancellationToken) == 0)
                throw AppErrors.MailTemplateNotFound;
        }

        /// <inheritdoc />
        public MailPreviewResponse Preview(MailPreviewRequest request)
        {
            var values = MailTemplateCatalog.SampleValues;
            var unsubscribeUrl = MailCategories.CanUnsubscribe(request.Category) ? renderer.ToAbsoluteUrl(MailLinks.UnsubscribePath) : null;
            // Yazılırken alanlar boş olabilir
            var content = new MailContentDto(
                request.Content.Subject ?? string.Empty, request.Content.Heading ?? string.Empty, request.Content.Body ?? string.Empty,
                request.Content.ImageUrl, request.Content.ButtonText, request.Content.ButtonUrl);
            return new MailPreviewResponse(
                MailRenderer.RenderSubject(content, values),
                renderer.RenderHtml(content, request.Category, values, unsubscribeUrl));
        }

        /// <inheritdoc />
        public async Task SendTestAsync(Guid userId, MailPreviewRequest request, CancellationToken cancellationToken = default)
        {
            var variables = MailTemplateCatalog.Find(request.TemplateCode)?.Variables ?? MailTemplateCatalog.CommonVariables;
            var content = MailContentRules.Normalize(request.Content, variables);
            var email = await context.Users.Where(u => u.Id == userId).Select(u => u.Email).FirstOrDefaultAsync(cancellationToken)
                ?? throw AppErrors.UserNotFound;

            var preview = Preview(request with { Content = content });
            var result = await mailSettingService.SendFromDefaultAsync(
                new OutgoingMail(email, $"[Deneme] {preview.Subject}", preview.Html, options.Value.SenderName), cancellationToken);
            if (!result.IsSent)
                throw AppErrors.MailTestFailed;
        }

        private async Task<MailTemplate?> FindRowAsync(SaveMailTemplateRequest request, MailTemplateDefinition? definition, CancellationToken cancellationToken)
        {
            if (definition is not null)
                return await context.MailTemplates.FirstOrDefaultAsync(t => t.Code == definition.Code, cancellationToken);
            if (request.Id is not { } id)
                return null;
            return await context.MailTemplates.FirstOrDefaultAsync(t => t.Id == id && t.Code == null, cancellationToken)
                ?? throw AppErrors.MailTemplateNotFound;
        }

        private static MailTemplateResponse ToResponse(MailTemplateDefinition definition, MailTemplate? row) => new(
            row?.Id,
            definition.Code,
            definition.Name,
            definition.Category,
            row is null ? definition.Content : ToContent(row),
            row?.IsActive ?? true,
            definition.IsAutomatic,
            definition.Trigger,
            row is not null && ToContent(row) != definition.Content,
            definition.Variables,
            row?.UpdatedDate);

        internal static MailContentDto ToContent(IMailContent content) =>
            new(content.Subject, content.Heading, content.Body, content.ImageUrl, content.ButtonText, content.ButtonUrl);
    }

    internal static class MailLinks
    {
        /// <summary>Client'taki giriş istemeyen sayfa; "?t=" ile gönderimin kimliği eklenir.</summary>
        public const string UnsubscribePath = "/unsubscribe";

        public static string Unsubscribe(Guid deliveryId) => $"{UnsubscribePath}?t={deliveryId:N}";
    }
}
