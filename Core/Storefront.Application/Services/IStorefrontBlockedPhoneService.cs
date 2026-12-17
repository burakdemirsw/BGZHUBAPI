using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Storefront.Application.DTOs.Conversation;
using Storefront.Domain.Entities;

namespace Storefront.Application.Services;

/// <summary>
/// Engelli numaralar: listedeki telefonla sohbete yazılamaz, kart işlemi yapılamaz. Telefon engelinin tek kaynağı bu
/// listedir; numara eklenince / çıkarılınca o numaranın bütün sohbetlerindeki engel işareti de değişir. Numaranın sohbeti,
/// başında o telefonun yazıldığı ya da siparişini o telefonla veren müşterinin sohbetidir.
/// </summary>
public interface IStorefrontBlockedPhoneService
{
    /// <summary>Şirketin engelli numaraları, son eklenen başta.</summary>
    Task<List<StorefrontBlockedPhoneResponse>> GetAllAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Numarayı engeller; henüz sohbet açmamış numara da eklenebilir. Zaten listedeyse STOREFRONT_077.</summary>
    Task<StorefrontBlockedPhoneResponse> AddAsync(Guid userId, AddStorefrontBlockedPhoneRequest request, CancellationToken cancellationToken = default);

    /// <summary>Numaranın engelini kaldırır; başka şirketin kaydı bulunamadı (STOREFRONT_078) sayılır.</summary>
    Task RemoveAsync(Guid userId, RemoveStorefrontBlockedPhoneRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sohbetteki kişiyi engeller ya da engelini kaldırır: telefonu biliniyorsa listeye yazılır / listeden çıkar,
    /// bilinmiyorsa yalnız bu sohbet işaretlenir. Oturum izlenen (tracking) kayıt olmalıdır.
    /// </summary>
    Task SetSessionBlockedAsync(StorefrontChatSession session, bool isBlocked, Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sohbetteki kişiyi kendiliğinden engeller (engelleyen kullanıcı yoktur); note listede nedeni olarak görünür. Telefonu
    /// bilinmiyorsa yalnız bu sohbet kapanır. Oturum izlenen (tracking) kayıt olmalıdır.
    /// </summary>
    Task BlockSessionAsync(StorefrontChatSession session, string note, CancellationToken cancellationToken = default);

    /// <summary>Numaranın engel kaydı; engelli değilse ya da cep telefonu değilse null.</summary>
    Task<StorefrontBlockedPhone?> FindAsync(Guid companyId, string? phone, CancellationToken cancellationToken = default);
}
