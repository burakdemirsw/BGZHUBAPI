using System;
using System.Threading;
using System.Threading.Tasks;
using CartReminder.Application.DTOs;

namespace CartReminder.Application.Services;

/// <summary>Hatırlatmayla birlikte verilecek hediye çekinin ayarları.</summary>
public interface ICartReminderVoucherService
{
    /// <summary>Seçili sitenin kategorileri ve markaları; siteden okunur.</summary>
    Task<CartReminderVoucherScopesResponse> GetScopesAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<CartReminderVoucherSettingResponse> SaveAsync(Guid userId, SaveCartReminderVoucherRequest request, CancellationToken cancellationToken = default);
}
