using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using OrderTracking.Application.DTOs.Return;
using OrderTracking.Application.Services;
using Wms.Domain.Entities;
using Wms.Domain.Enums;
using Wms.Persistance.Context;

namespace OrderTracking.Persistance.Concretes.Services.Queries
{
    /// <summary>
    /// İade talebi ekranının kod tablosu okumaları. Kod ve açıklama ayrı tablolarda durduğu için
    /// <see cref="WmsHubDbContext"/> üzerinden salt okunur join yapılır; kayıt yazılmaz.
    /// </summary>
    public sealed class WmsReturnCatalogService : IWmsReturnCatalogService
    {
        private const string Lang = WmsDefaults.LangCode;

        private readonly WmsHubDbContext _context;

        public WmsReturnCatalogService(WmsHubDbContext context)
        {
            _context = context;
        }

        /// <summary>Şirketin aktif iade sebepleri, sıralarına göre.</summary>
        public async Task<List<WmsReturnClaimReasonOptionResponse>> GetReturnReasonsAsync(
            Guid companyId,
            CancellationToken cancellationToken = default)
        {
            return await _context.Set<WmsReturnClaimReason>().AsNoTracking()
                .Where(r => r.CompanyId == companyId && r.IsActive)
                .OrderBy(r => r.SortOrder).ThenBy(r => r.ReturnCode)
                .Select(r => new WmsReturnClaimReasonOptionResponse(r.ReturnCode, r.ReturnReasonDescription, r.SortOrder))
                .ToListAsync(cancellationToken);
        }

        /// <summary>
        /// İade sonrası işlem seçenekleri (tüm şirketler için ortak), sıralarına göre.
        /// Engellenen seçenekler müşteriye sunulmaz; belge detayında kodun açıklaması okunmaya devam eder.
        /// </summary>
        public async Task<List<WmsAfterReturnClaimActionOptionResponse>> GetAfterReturnActionsAsync(
            CancellationToken cancellationToken = default)
        {
            return await _context.Set<WmsAfterReturnClaimAction>().AsNoTracking()
                .Where(a => !a.IsBlocked)
                .OrderBy(a => a.SortOrder).ThenBy(a => a.ActionCode)
                .Select(a => new WmsAfterReturnClaimActionOptionResponse(a.ActionCode, a.ActionDescription, a.SortOrder))
                .ToListAsync(cancellationToken);
        }

        /// <summary>
        /// Şirketin iade öncesi bilgilendirme maddeleri, sıralarına göre.
        /// </summary>
        public async Task<List<WmsBeforeReturnClaimInstructionResponse>> GetBeforeClaimInstructionsAsync(
            Guid companyId,
            CancellationToken cancellationToken = default)
        {
            return await _context.Set<WmsBeforeReturnClaimInstruction>().AsNoTracking()
                .Where(i => i.CompanyId == companyId)
                .OrderBy(i => i.SortOrder)
                .Select(i => new WmsBeforeReturnClaimInstructionResponse(i.SortOrder, i.Content))
                .ToListAsync(cancellationToken);
        }
    }
}
