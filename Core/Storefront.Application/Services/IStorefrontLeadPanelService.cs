using System;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Lead;

namespace Storefront.Application.Services;

/// <summary>Panelin Talepler ekranı: sohbetten bırakılan talepleri listeler, durumunu ve notunu değiştirir.</summary>
public interface IStorefrontLeadPanelService
{
    /// <summary>Talepler (en yeni önce) ve durum sayıları.</summary>
    Task<StorefrontLeadListResponse> GetListAsync(Guid userId, StorefrontLeadListRequest request, CancellationToken cancellationToken = default);

    /// <summary>Durumu ve / ya da notu değiştirir; başka şirketin talebi bulunamadı sayılır.</summary>
    Task<StorefrontLeadResponse> UpdateAsync(Guid userId, UpdateStorefrontLeadRequest request, CancellationToken cancellationToken = default);
}
