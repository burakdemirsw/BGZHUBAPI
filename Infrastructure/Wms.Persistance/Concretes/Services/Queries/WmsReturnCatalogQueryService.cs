using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Return;
using Wms.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Services.Queries
{
    /// <summary>
    /// İade talebi ekranının kod tablosu okumaları. Kod ve açıklama ayrı tablolarda durduğu için
    /// <see cref="WmsDbContext"/> üzerinden salt okunur join yapılır; kayıt yazılmaz.
    /// </summary>
    public sealed class WmsReturnCatalogQueryService : IWmsReturnCatalogQueryService
    {
        private const string Lang = WmsDefaults.LangCode;

        private readonly WmsDbContext _context;

        public WmsReturnCatalogQueryService(WmsDbContext context)
        {
            _context = context;
        }

        /// <summary>Şirketin aktif iade sebepleri, sıralarına göre.</summary>
        public async Task<List<WmsReturnReasonOptionResponse>> GetReturnReasonsAsync(
            Guid companyId,
            CancellationToken cancellationToken = default)
        {
            return await _context.Set<WmsReturnReason>().AsNoTracking()
                .Where(r => r.CompanyId == companyId && r.IsActive)
                .OrderBy(r => r.SortOrder).ThenBy(r => r.ReturnCode)
                .Select(r => new WmsReturnReasonOptionResponse(r.ReturnCode, r.ReturnReasonDescription, r.SortOrder))
                .ToListAsync(cancellationToken);
        }

        /// <summary>Şirketin iade sonrası işlem seçenekleri, sıralarına göre.</summary>
        public async Task<List<WmsAfterReturnActionOptionResponse>> GetAfterReturnActionsAsync(
            Guid companyId,
            CancellationToken cancellationToken = default)
        {
            return await _context.Set<WmsAfterReturnAction>().AsNoTracking()
                .Where(a => a.CompanyId == companyId)
                .OrderBy(a => a.SortOrder).ThenBy(a => a.ActionCode)
                .Select(a => new WmsAfterReturnActionOptionResponse(a.ActionCode, a.ActionDescription, a.SortOrder))
                .ToListAsync(cancellationToken);
        }

        /// <summary>
        /// Şirketin iade öncesi bilgilendirme maddeleri, sıralarına göre.
        /// </summary>
        public async Task<List<WmsBeforeClaimInstructionResponse>> GetBeforeClaimInstructionsAsync(
            Guid companyId,
            CancellationToken cancellationToken = default)
        {
            return await _context.Set<WmsBeforeClaimInstruction>().AsNoTracking()
                .Where(i => i.CompanyId == companyId)
                .OrderBy(i => i.SortOrder)
                .Select(i => new WmsBeforeClaimInstructionResponse(i.SortOrder, i.Content))
                .ToListAsync(cancellationToken);
        }
    }
}
