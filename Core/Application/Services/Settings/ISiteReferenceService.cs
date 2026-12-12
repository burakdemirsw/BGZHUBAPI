#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.SiteReference;

namespace Application.Services
{
    /// <summary>
    /// Ana sayfadaki referans firmalar (dbo.SiteReferences): Sistem Yöneticisi panelden ekler, sıralar, siler.
    /// </summary>
    public interface ISiteReferenceService
    {
        /// <summary>Bütün referanslar, ana sayfadaki sırasıyla (pasifler dahil).</summary>
        Task<List<SiteReferenceResponse>> GetListAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Referans ekler ya da düzeltir; istenen sıraya yerleştirip diğerlerini kaydırır. Aynı adda ikinci referans
        /// eklenemez.
        /// </summary>
        Task<SiteReferenceResponse> SaveAsync(SaveSiteReferenceRequest request, CancellationToken cancellationToken = default);

        /// <summary>Referansı siler ve kalanların sırasını kapatır.</summary>
        Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    }
}
