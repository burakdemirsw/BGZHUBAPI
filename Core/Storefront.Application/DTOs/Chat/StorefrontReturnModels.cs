using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.Chat;

/// <summary>Ziyaretçinin siparişine neden baktığı; kartların yazısını ve düğmelerini belirler.</summary>
public enum StorefrontOrderIntent
{
    /// <summary>Durumunu / kargosunu soruyor.</summary>
    View,
    Cancel,
    /// <summary>İade ya da değişim istiyor.</summary>
    Return,
}

/// <summary>
/// Talep açılabiliyorsa form, açılamıyorsa ziyaretçiye söylenecek nedenler.
/// </summary>
public sealed record StorefrontReturnForm(StorefrontReturnFormCard? Card, IReadOnlyList<string> BlockReasons);

/// <summary>Açılacak talep. Products: siparişin ürünleri (sonuç kartında adları yazılır); Ip talebe yazılır.</summary>
public sealed record StorefrontReturnRequest(
    string OrderNumber,
    IReadOnlyList<StorefrontReturnProduct> Products,
    StorefrontReturnInput Input,
    string? Ip);

public sealed record StorefrontReturnProduct(string LineId, string Name, string? Options);

/// <summary>
/// İade / değişim formu. ActionCode: formdaki işlemlerden biri; CargoId: birden çok kargo firması varsa seçilen. Iban / IbanOwner
/// yalnız tutarın hesaba aktarıldığı işlemde istenir; sohbete yazılmaz, yalnız talebe geçer.
/// </summary>
public record StorefrontReturnInput(
    IReadOnlyList<StorefrontReturnLineInput>? Lines,
    string? ActionCode = null,
    Guid? CargoId = null,
    string? Note = null,
    string? Iban = null,
    string? IbanOwner = null);

/// <summary>VariantId: değişimde yerine istenen beden / renk. Photos: ürünün fotoğrafları (base64).</summary>
public record StorefrontReturnLineInput(
    string? LineId,
    int Quantity,
    string? ReasonCode = null,
    string? VariantId = null,
    IReadOnlyList<string>? Photos = null);

/// <summary>Değişim formunda seçilen ürünlerin yerine istenebilecek beden / renkler.</summary>
public record StorefrontReturnVariantsRequest(string PublicKey, string SessionToken, string? OrderNumber, IReadOnlyList<string>? LineIds);

public record StorefrontReturnVariantsResponse(IReadOnlyList<StorefrontReturnLineVariants> Lines);

/// <summary>Gönderilebilecek seçenek kalmadıysa Variants boştur.</summary>
public record StorefrontReturnLineVariants(string LineId, IReadOnlyList<StorefrontReturnVariant> Variants);

/// <summary>MaxQuantity: gönderilebilecek en fazla adet. IsSame: siparişteki ürünün aynısı (yenisi gönderilir).</summary>
public record StorefrontReturnVariant(string VariantId, string Name, int MaxQuantity, bool IsSame);
