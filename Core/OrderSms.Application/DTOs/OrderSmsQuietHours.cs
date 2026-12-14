using System;

namespace OrderSms.Application.DTOs;

/// <summary>Kendiliğinden SMS gitmeyen saat aralığı (yerel saat). Başlangıç dahil, bitiş dahil değildir.</summary>
public sealed record OrderSmsQuietHours(TimeOnly Start, TimeOnly End)
{
    /// <summary>
    /// Verilen an sessiz saatteyse aralığın biteceği an, değilse null. Başlangıç bitişten büyükse aralık gece yarısını geçer
    /// (22:00–09:00).
    /// </summary>
    public DateTime? EndAfter(DateTime localTime)
    {
        // TimeOnly.IsBetween gece yarısını geçen aralığı da bilir.
        var time = TimeOnly.FromDateTime(localTime);
        if (!time.IsBetween(Start, End))
            return null;

        var day = time < End ? localTime.Date : localTime.Date.AddDays(1);
        return day.Add(End.ToTimeSpan());
    }
}
