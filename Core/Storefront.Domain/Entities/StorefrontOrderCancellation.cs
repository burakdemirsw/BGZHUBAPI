using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontOrderCancellations — müşterinin sohbetten iptal ettiği (ya da iptalini istediği) site siparişi (Siparişler →
/// İptaller). Sipariş sohbetten verilmemiş olabileceği için bilgileri iptal anındaki hâliyle buraya yazılır; kayıt değişmez.
/// </summary>
public class StorefrontOrderCancellation : BaseEntity
{
    public Guid CompanyId { get; set; }
    /// <summary>İptalin yapıldığı sohbet.</summary>
    public Guid SessionId { get; set; }
    /// <summary>Sitedeki sipariş numarası.</summary>
    public string OrderNumber { get; set; } = string.Empty;
    /// <summary>
    /// true: sipariş iptal edilmedi, müşteri iptalini istedi; mağaza sonuçlandırır. Ticimax'te sipariş "iptal talebi" durumuna da
    /// alınır, ikas ve Shopify'da talep yalnız bu kayıttadır.
    /// </summary>
    public bool IsRequest { get; set; }
    /// <summary>SMS koduyla doğrulanan telefon (5XXXXXXXXX).</summary>
    public string Phone { get; set; } = string.Empty;
    public string? CustomerName { get; set; }
    public string? PaymentMethodName { get; set; }
    public DateOnly? OrderDate { get; set; }
    public decimal OrderTotal { get; set; }
    public int ItemCount { get; set; }
    /// <summary>Siparişteki ürünler, örn. "Keten Elbise (M / Siyah) x1, Kemer x2".</summary>
    public string? ProductSummary { get; set; }
    /// <summary>Tutar mağazaya ödenmişti (kapıda ödeme sayılmaz); iadesini mağaza yapar.</summary>
    public bool IsPaid { get; set; }
    /// <summary>Sipariş başka bir programa (ERP) aktarılmıştı; orada da iptal edilmesi gerekebilir.</summary>
    public bool IsExported { get; set; }
}
