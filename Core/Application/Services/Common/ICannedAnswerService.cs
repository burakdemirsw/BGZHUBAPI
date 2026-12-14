#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.CannedAnswer;

namespace Application.Services;

/// <summary>
/// Hazır cevaplar: bütün uygulamaların tek listesi, uygulama koduyla ayrılır. İşlemler istek yapan kullanıcının şirketiyle ve
/// lisansındaki uygulamalarla sınırlıdır; başka şirketin kaydı bulunamadı sayılır.
/// </summary>
public interface ICannedAnswerService
{
    /// <summary>Şirketin o uygulamadaki hazır cevapları (pasifler dahil), aktifler önce, ada göre.</summary>
    Task<List<CannedAnswerResponse>> GetListAsync(Guid userId, CannedAnswerListRequest request, CancellationToken cancellationToken = default);

    /// <summary>Hazır cevap ekler; kısayol şirketin aynı uygulamasında tekil olmalı.</summary>
    Task<CannedAnswerResponse> CreateAsync(Guid userId, CreateCannedAnswerRequest request, CancellationToken cancellationToken = default);

    /// <summary>Hazır cevabı günceller (aktif / pasif dahil).</summary>
    Task<CannedAnswerResponse> UpdateAsync(Guid userId, UpdateCannedAnswerRequest request, CancellationToken cancellationToken = default);

    /// <summary>Hazır cevabı siler.</summary>
    Task DeleteAsync(Guid userId, CannedAnswerIdRequest request, CancellationToken cancellationToken = default);
}
