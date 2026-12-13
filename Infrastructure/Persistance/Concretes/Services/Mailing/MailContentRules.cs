#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Application.DTOs.Mailing;
using Domain.Exceptions;

namespace Persistance.Concretes.Services.Mailing
{
    /// <summary>Panelde yazılan mailin kuralları; şablon ve toplu gönderim ortak kullanır.</summary>
    internal static class MailContentRules
    {
        private const int MaxNameLength = 150;
        private const int MaxSubjectLength = 200;
        private const int MaxBodyLength = 10_000;
        private const int MaxButtonLength = 60;
        private const int MaxUrlLength = 500;

        /// <summary>Boşlukları temizler; kurallara uymayan içerikte hata verir.</summary>
        public static MailContentDto Normalize(MailContentDto? content, IReadOnlyList<string> variables)
        {
            var normalized = new MailContentDto(
                (content?.Subject ?? string.Empty).Trim(),
                (content?.Heading ?? string.Empty).Trim(),
                (content?.Body ?? string.Empty).ReplaceLineEndings("\n").Trim(),
                NullIfEmpty(content?.ImageUrl),
                NullIfEmpty(content?.ButtonText),
                NullIfEmpty(content?.ButtonUrl));

            if (normalized.Subject.Length is 0 or > MaxSubjectLength || normalized.Heading.Length is 0 or > MaxSubjectLength
                || normalized.Body.Length is 0 or > MaxBodyLength || normalized.ButtonText?.Length > MaxButtonLength)
                throw AppErrors.MailContentInvalid(MaxSubjectLength, MaxBodyLength, MaxButtonLength);
            if (normalized.ButtonText is null != normalized.ButtonUrl is null)
                throw AppErrors.MailButtonIncomplete;
            if (normalized.ButtonUrl is { } buttonUrl && !IsPanelPath(buttonUrl) && !IsHttps(buttonUrl))
                throw AppErrors.MailUrlInvalid("Düğme adresi https:// ile, panel sayfası ise / ile başlamalı.");
            if (normalized.ImageUrl is { } imageUrl && !IsHttps(imageUrl))
                throw AppErrors.MailUrlInvalid("Görsel adresi https:// ile başlamalı.");

            var unknown = MailRenderer.VariablesOf(normalized).FirstOrDefault(name => !variables.Contains(name));
            return unknown is null ? normalized : throw AppErrors.MailVariableUnknown(unknown);
        }

        public static string NormalizeName(string? name)
        {
            var value = (name ?? string.Empty).Trim();
            return value.Length is > 0 and <= MaxNameLength ? value : throw AppErrors.MailNameInvalid(MaxNameLength);
        }

        private static bool IsPanelPath(string url) =>
            url.Length <= MaxUrlLength && url.StartsWith('/') && !url.StartsWith("//", StringComparison.Ordinal);

        private static bool IsHttps(string url) =>
            url.Length <= MaxUrlLength && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;

        private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
