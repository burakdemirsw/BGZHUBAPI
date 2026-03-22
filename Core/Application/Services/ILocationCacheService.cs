using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Domain.Entities;

namespace Application.Services;

/// <summary>
/// Şehir ve ilçe verilerini cache'leyerek fuzzy matching ile sunar.
/// </summary>
public interface ILocationCacheService
{
    /// <summary>
    /// Türkiye'deki tüm aktif şehirleri döner (cache'li).
    /// </summary>
    Task<IReadOnlyList<City>> GetCitiesAsync();

    /// <summary>
    /// Bir şehre ait tüm aktif ilçeleri döner (cache'li).
    /// </summary>
    Task<IReadOnlyList<District>> GetDistrictsByCityIdAsync(Guid cityId);

    /// <summary>
    /// Fuzzy matching ile şehir bulur. Yazım hatalarını tolere eder.
    /// </summary>
    Task<City?> FindCityAsync(string input);

    /// <summary>
    /// Fuzzy matching ile ilçe bulur. Yazım hatalarını tolere eder.
    /// </summary>
    Task<District?> FindDistrictAsync(Guid cityId, string input);
}
