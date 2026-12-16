using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.StorefrontReportSettings — Raporlar ekranındaki kazanç hesabının şirket başına varsayımları (şirkette tek kayıt).
/// Kayıt yoksa StorefrontReportService'in varsayılanları kullanılır; sohbet davranışını etkilemez.
/// </summary>
public class StorefrontReportSetting : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>Asistanın bir cevabının yerine temsilcinin harcayacağı süre (dakika); kazanılan zaman bununla hesaplanır.</summary>
    public decimal MinutesPerReply { get; set; }

    /// <summary>Bir temsilcinin aylık çalışma saati; kazanılan zamanın kaç çalışana denk geldiği bununla hesaplanır.</summary>
    public int MonthlyWorkHours { get; set; }

    /// <summary>Temsilcinin saatlik maliyeti (TL); girilmediyse maliyet kazancı hesaplanmaz.</summary>
    public decimal? HourlyCost { get; set; }

    public Guid? UpdatedByUserId { get; set; }
}
