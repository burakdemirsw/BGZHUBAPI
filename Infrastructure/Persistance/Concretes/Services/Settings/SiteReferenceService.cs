#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.SiteReference;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Persistance.Concretes.Services
{
    /// <inheritdoc />
    public class SiteReferenceService : ISiteReferenceService
    {
        private const int MaxNameLength = 100;
        private const int MaxUrlLength = 500;
        private const int MaxPartnerTitleLength = 60;

        private readonly ISiteReferenceRepository _siteReferenceRepository;
        private readonly IHomeContentService _homeContentService;

        public SiteReferenceService(ISiteReferenceRepository siteReferenceRepository, IHomeContentService homeContentService)
        {
            _siteReferenceRepository = siteReferenceRepository;
            _homeContentService = homeContentService;
        }

        /// <inheritdoc />
        public async Task<List<SiteReferenceResponse>> GetListAsync(CancellationToken cancellationToken = default)
        {
            List<SiteReference> references = await OrderedQuery(tracking: false).ToListAsync(cancellationToken);
            return references.Select(MapToResponse).ToList();
        }

        /// <inheritdoc />
        public async Task<SiteReferenceResponse> SaveAsync(SaveSiteReferenceRequest request, CancellationToken cancellationToken = default)
        {
            string name = (request.Name ?? string.Empty).Trim();
            if (name.Length is 0 or > MaxNameLength)
                throw AppErrors.SiteReferenceNameInvalid(MaxNameLength);
            string? siteUrl = NormalizeUrl(request.SiteUrl, allowHttp: true);
            string? logoUrl = NormalizeUrl(request.LogoUrl, allowHttp: false);
            string kind = string.IsNullOrWhiteSpace(request.Kind) ? SiteReferenceKinds.Reference : request.Kind.Trim().ToLowerInvariant();
            if (!SiteReferenceKinds.All.Contains(kind))
                throw AppErrors.SiteReferenceKindInvalid;
            bool isPartner = kind == SiteReferenceKinds.Partner;
            string? partnerTitle = isPartner ? NormalizePartnerTitle(request.PartnerTitle, required: true) : null;
            string? partnerTitleEn = isPartner ? NormalizePartnerTitle(request.PartnerTitleEn, required: false) : null;

            // Sıra ve ad tekliği tür içindedir: aynı firma hem referans hem iş ortağı olabilir
            List<SiteReference> all = await OrderedQuery(tracking: true).ToListAsync(cancellationToken);
            if (all.Any(r => r.Id != request.Id && r.Kind == kind && string.Equals(r.Name, name, StringComparison.CurrentCultureIgnoreCase)))
                throw AppErrors.SiteReferenceAlreadyExists;

            DateTime now = DateTime.UtcNow;
            SiteReference? reference;
            int? currentIndex = null;
            if (request.Id is Guid id)
            {
                reference = all.FirstOrDefault(r => r.Id == id) ?? throw AppErrors.SiteReferenceNotFound;
                if (reference.Kind == kind)
                    currentIndex = SameKind(all, kind).IndexOf(reference);
                else
                    Renumber(SameKind(all, reference.Kind).Where(r => r != reference).ToList(), now); // eski türünde boşluk kalmasın
            }
            else
            {
                reference = new SiteReference { Id = Guid.NewGuid(), CreatedDate = now };
                await _siteReferenceRepository.AddAsync(reference);
            }

            List<SiteReference> siblings = SameKind(all, kind).Where(r => r != reference).ToList();
            reference.Kind = kind;
            reference.Name = name;
            reference.PartnerTitle = partnerTitle;
            reference.PartnerTitleEn = partnerTitleEn;
            reference.SiteUrl = siteUrl;
            reference.LogoUrl = logoUrl;
            reference.IsLogoLight = request.IsLogoLight;
            reference.IsActive = request.IsActive;
            reference.UpdatedDate = now;

            int targetIndex = request.OrderIndex is int order
                ? Math.Clamp(order - 1, 0, siblings.Count)
                : Math.Min(currentIndex ?? siblings.Count, siblings.Count);
            siblings.Insert(targetIndex, reference);
            Renumber(siblings, now);

            await _siteReferenceRepository.SaveChangesAsync();
            _homeContentService.Invalidate();
            return MapToResponse(reference);
        }

        /// <inheritdoc />
        public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        {
            List<SiteReference> all = await OrderedQuery(tracking: true).ToListAsync(cancellationToken);
            SiteReference reference = all.FirstOrDefault(r => r.Id == id) ?? throw AppErrors.SiteReferenceNotFound;

            _siteReferenceRepository.Remove(reference);
            Renumber(SameKind(all, reference.Kind).Where(r => r != reference).ToList(), DateTime.UtcNow);

            await _siteReferenceRepository.SaveChangesAsync();
            _homeContentService.Invalidate();
        }

        private IQueryable<SiteReference> OrderedQuery(bool tracking) =>
            _siteReferenceRepository.GetAll(tracking).OrderBy(r => r.Kind).ThenBy(r => r.OrderIndex).ThenBy(r => r.Name);

        private static List<SiteReference> SameKind(List<SiteReference> all, string kind) =>
            all.Where(r => r.Kind == kind).ToList();

        private static string? NormalizePartnerTitle(string? value, bool required)
        {
            string title = (value ?? string.Empty).Trim();
            if (title.Length > MaxPartnerTitleLength || (required && title.Length == 0))
                throw AppErrors.SiteReferencePartnerTitleInvalid(MaxPartnerTitleLength);
            return title.Length == 0 ? null : title;
        }

        private static void Renumber(List<SiteReference> references, DateTime now)
        {
            for (int i = 0; i < references.Count; i++)
            {
                if (references[i].OrderIndex == i + 1)
                    continue;
                references[i].OrderIndex = i + 1;
                references[i].UpdatedDate = now;
            }
        }

        // Adres ana sayfada bağlantı / görsel olarak basılır: yalnız http(s). Logo, https sayfada görünsün diye https olmalı.
        private static string? NormalizeUrl(string? value, bool allowHttp)
        {
            string url = (value ?? string.Empty).Trim();
            if (url.Length == 0)
                return null;

            bool isValid = url.Length <= MaxUrlLength
                && Uri.TryCreate(url, UriKind.Absolute, out Uri? uri)
                && (uri.Scheme == Uri.UriSchemeHttps || (allowHttp && uri.Scheme == Uri.UriSchemeHttp));
            if (!isValid)
                throw allowHttp ? AppErrors.SiteReferenceSiteUrlInvalid : AppErrors.SiteReferenceLogoUrlInvalid;
            return url;
        }

        private static SiteReferenceResponse MapToResponse(SiteReference reference) =>
            new(reference.Id, reference.Name, reference.SiteUrl, reference.LogoUrl, reference.IsLogoLight,
                reference.OrderIndex, reference.IsActive, reference.CreatedDate, reference.UpdatedDate,
                reference.Kind, reference.PartnerTitle, reference.PartnerTitleEn);
    }
}
