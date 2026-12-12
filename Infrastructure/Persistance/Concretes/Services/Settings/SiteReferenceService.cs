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

            List<SiteReference> references = await OrderedQuery(tracking: true).ToListAsync(cancellationToken);
            if (references.Any(r => r.Id != request.Id && string.Equals(r.Name, name, StringComparison.CurrentCultureIgnoreCase)))
                throw AppErrors.SiteReferenceAlreadyExists;

            DateTime now = DateTime.UtcNow;
            SiteReference? reference;
            int currentIndex;
            if (request.Id is Guid id)
            {
                reference = references.FirstOrDefault(r => r.Id == id) ?? throw AppErrors.SiteReferenceNotFound;
                currentIndex = references.IndexOf(reference);
                references.RemoveAt(currentIndex);
            }
            else
            {
                reference = new SiteReference { Id = Guid.NewGuid(), CreatedDate = now };
                currentIndex = references.Count;
                await _siteReferenceRepository.AddAsync(reference);
            }

            reference.Name = name;
            reference.SiteUrl = siteUrl;
            reference.LogoUrl = logoUrl;
            reference.IsLogoLight = request.IsLogoLight;
            reference.IsActive = request.IsActive;
            reference.UpdatedDate = now;

            int targetIndex = request.OrderIndex is int order ? Math.Clamp(order - 1, 0, references.Count) : currentIndex;
            references.Insert(targetIndex, reference);
            Renumber(references, now);

            await _siteReferenceRepository.SaveChangesAsync();
            _homeContentService.Invalidate();
            return MapToResponse(reference);
        }

        /// <inheritdoc />
        public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        {
            List<SiteReference> references = await OrderedQuery(tracking: true).ToListAsync(cancellationToken);
            SiteReference reference = references.FirstOrDefault(r => r.Id == id) ?? throw AppErrors.SiteReferenceNotFound;

            references.Remove(reference);
            _siteReferenceRepository.Remove(reference);
            Renumber(references, DateTime.UtcNow);

            await _siteReferenceRepository.SaveChangesAsync();
            _homeContentService.Invalidate();
        }

        private IQueryable<SiteReference> OrderedQuery(bool tracking) =>
            _siteReferenceRepository.GetAll(tracking).OrderBy(r => r.OrderIndex).ThenBy(r => r.Name);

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
                reference.OrderIndex, reference.IsActive, reference.CreatedDate, reference.UpdatedDate);
    }
}
