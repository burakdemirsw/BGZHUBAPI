using Ai.Application.DTOs.Report;
using Domain.Exceptions;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>İstemciden gelen dönem kodunun denetimi.</summary>
internal static class AiReportPeriodGuard
{
    /// <summary>Boşsa ya da kaynak tarih almıyorsa null.</summary>
    internal static string? ValidateOverride(string? period, bool supportsPeriod)
    {
        if (!supportsPeriod || string.IsNullOrWhiteSpace(period))
            return null;

        return AiReportPeriods.IsValid(period) ? period.Trim() : throw AppErrors.AiReportInvalidRequest("Seçilen dönem geçersiz.");
    }
}
