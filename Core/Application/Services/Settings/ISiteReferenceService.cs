#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.SiteReference;

namespace Application.Services
{
    /// <summary>
    /// Herkese açık sayfalardaki referans firmalar ve iş ortakları (dbo.SiteReferences, <c>Kind</c>): Sistem Yöneticisi panelden
    /// ekler, sıralar, siler. Sıra ve ad tekliği tür içindedir.
    /// </summary>
    public interface ISiteReferenceService
    {
        /// <summary>Bütün referanslar ve iş ortakları, türe ve sıraya göre (pasifler dahil).</summary>
        Task<List<SiteReferenceResponse>> GetListAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Referans / iş ortağı ekler ya da düzeltir; türü içinde istenen sıraya yerleştirip diğerlerini kaydırır. Aynı türde
        /// aynı adla ikinci kayıt eklenemez; iş ortağında logonun yanındaki yazı zorunludur.
        /// </summary>
        Task<SiteReferenceResponse> SaveAsync(SaveSiteReferenceRequest request, CancellationToken cancellationToken = default);

        /// <summary>Referansı siler ve kalanların sırasını kapatır.</summary>
        Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    }
}
