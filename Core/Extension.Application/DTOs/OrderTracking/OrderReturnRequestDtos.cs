using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.OrderTracking;

/// <summary>
/// Siparişe iade / değişim talebi açılabiliyorsa form (<paramref name="Form"/>), açılamıyorsa müşteriye gösterilecek nedenler.
/// </summary>
public sealed record OrderReturnFormResult(OrderReturnForm? Form, IReadOnlyList<string> BlockReasons);

/// <summary>Talep açarken müşteriye sorulacaklar; şirketin tanımlarından ve iade kurallarından gelir.</summary>
/// <param name="Lines">Yalnız iade edilebilir adedi kalan ürünler.</param>
/// <param name="Reasons">Boşsa neden sorulmaz.</param>
/// <param name="Actions">Siparişin ödeme tipine uyan işlemler (karta iade, hesaba iade, değişim, hediye çeki).</param>
/// <param name="CargoCompanies">Birden çoksa müşteri seçer.</param>
/// <param name="Instructions">Talepten önce müşteriye gösterilecek maddeler.</param>
/// <param name="IsPhotoEnabled">Şirket fotoğraf istiyor; hangi nedende isteneceği <see cref="OrderReturnFormReason.IsPhotoAsked"/>'dadır.</param>
/// <param name="IsPhotoRequired">Fotoğraf istenen nedende fotoğrafsız talep açılamaz.</param>
public sealed record OrderReturnForm(
    string OrderNumber,
    IReadOnlyList<OrderReturnFormLine> Lines,
    IReadOnlyList<OrderReturnFormReason> Reasons,
    IReadOnlyList<OrderReturnFormAction> Actions,
    IReadOnlyList<OrderReturnFormCargo> CargoCompanies,
    IReadOnlyList<string> Instructions,
    bool IsPhotoEnabled,
    bool IsPhotoRequired,
    int MaxPhotosPerLine);

public sealed record OrderReturnFormLine(string LineId, string? ProductName, string? Options, int MaxQuantity, string? ImageUrl);

public sealed record OrderReturnFormReason(string Code, string Name, bool IsPhotoAsked);

/// <param name="NeedsIban">Tutar hesaba aktarılır; IBAN ve hesap sahibi istenir.</param>
/// <param name="NeedsVariant">Müşteri her ürünün yerine istediği beden / rengi seçer.</param>
/// <param name="Note">İşlemin müşteriye gösterilecek açıklaması (ör. hediye çekinin geçerlilik süresi).</param>
/// <param name="IsExchange">
/// İşlem değişimdir (para iadesi değil). Şirket beden / renk seçimini kapattıysa da değişimdir, yalnız <paramref name="NeedsVariant"/>
/// false olur. Çağıran uygulama iade ve değişimi ayrı açabilir (<see cref="OrderReturnRequest.IsExchangeAllowed"/>).
/// </param>
public sealed record OrderReturnFormAction(string Code, string Name, bool NeedsIban, bool NeedsVariant, string? Note, bool IsExchange = false);

public sealed record OrderReturnFormCargo(Guid Id, string Name);

/// <summary>Sipariş satırının yerine istenebilecek beden / renkler; kalmadıysa liste boştur.</summary>
public sealed record OrderReturnVariantOptions(string LineId, IReadOnlyList<OrderReturnVariant> Variants);

/// <param name="IsSame">Siparişteki ürünün aynısı (yenisi gönderilir).</param>
public sealed record OrderReturnVariant(string VariantId, string Name, int MaxQuantity, bool IsSame);

/// <summary>Müşterinin doldurduğu talep.</summary>
/// <param name="CargoId">Boşsa şirketin ilk kargo firması kullanılır.</param>
/// <param name="IsReturnAllowed">Değişim dışındaki işlemle (ya da işlem tanımlı değilse işlemsiz) talep açılabilir.</param>
/// <param name="IsExchangeAllowed">Değişim işlemiyle talep açılabilir. İzin verilmeyen işlemle gelen talep reddedilir.</param>
public sealed record OrderReturnRequest(
    string OrderNumber,
    IReadOnlyList<OrderReturnRequestLine> Lines,
    string? ActionCode,
    Guid? CargoId,
    string? Note,
    string? Iban,
    string? IbanOwner,
    string? CreatedIp,
    bool IsReturnAllowed = true,
    bool IsExchangeAllowed = true);

/// <param name="Photos">Base64.</param>
public sealed record OrderReturnRequestLine(
    string LineId,
    int Quantity,
    string? ReasonCode,
    string? VariantId,
    IReadOnlyList<string>? Photos);

/// <summary>Açılan talep ve paketin kargoya nasıl verileceği.</summary>
/// <param name="CargoReference">Kargo firmasında açılan gönderinin numarası; açılamadıysa null, paket müşteri numarasıyla verilir.</param>
/// <param name="ValidUntil">Paketin kargoya verilmesi gereken son gün.</param>
/// <param name="IsApproved">Talep şirketin otomatik onay kuralına uydu.</param>
public sealed record OrderReturnResult(
    string ClaimNumber,
    string? ActionName,
    string? CargoCompanyName,
    string? CargoCustomerNo,
    string? CargoAccountTitle,
    string? CargoReference,
    DateTime ValidUntil,
    bool IsApproved);
