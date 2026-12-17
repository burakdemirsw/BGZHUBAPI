using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.Lead;

/// <summary>Talebin panelde izlenen durumu; ekranda Türkçe adıyla gösterilir.</summary>
public static class StorefrontLeadStatusNames
{
    public const string New = "new";
    public const string Contacted = "contacted";
    public const string Won = "won";
    public const string Lost = "lost";
}

/// <summary>
/// Panel: sohbetten bırakılan talepler. Şirket istekte gelmez. Search: ad, telefon, e-posta, konu, açıklama. Status:
/// <see cref="StorefrontLeadStatusNames"/>, boş hepsi. Tarihler talebin bırakıldığı Türkiye günüdür (bitiş dahil).
/// </summary>
public record StorefrontLeadListRequest(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? Status = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null);

/// <summary>
/// Talep. Topic: asistanın yazdığı konu. Message / PreferredTime: ziyaretçinin forma yazdıkları. Note: ekibin notu.
/// UpdatedByName: durumu ya da notu son değiştiren kullanıcı (hiç değişmediyse null).
/// </summary>
public record StorefrontLeadResponse(
    Guid Id,
    Guid SessionId,
    string Status,
    string FullName,
    string? Phone,
    string? Email,
    string? Topic,
    string? Message,
    string? PreferredTime,
    string? Note,
    string? UpdatedByName,
    DateTime CreatedDate,
    DateTime UpdatedDate);

/// <summary>Arama ve tarihe uyan taleplerin dağılımı (seçili durumdan bağımsız).</summary>
public record StorefrontLeadCountsResponse(int All, int New, int Contacted, int Won, int Lost);

public record StorefrontLeadListResponse(
    IReadOnlyList<StorefrontLeadResponse> Items,
    int TotalCount,
    StorefrontLeadCountsResponse Counts);

/// <summary>Talebin durumu ve notu; verilmeyen (null) alan korunur, boş not siler.</summary>
public record UpdateStorefrontLeadRequest(Guid Id, string? Status = null, string? Note = null);

/// <summary>Bildirimin konusu olan talep.</summary>
/// <param name="CompanyId">Talebin şirketi.</param>
/// <param name="LeadId">Talep.</param>
/// <param name="FullName">Yalnız bildirim metninde gösterilir.</param>
/// <param name="Phone">Yalnız bildirim metninde gösterilir.</param>
/// <param name="Topic">Asistanın yazdığı kısa konu.</param>
/// <param name="PreferredTime">Ziyaretçinin aranmak istediği zaman.</param>
public sealed record StorefrontLeadPush(
    Guid CompanyId,
    Guid LeadId,
    string FullName,
    string? Phone,
    string? Topic,
    string? PreferredTime);
