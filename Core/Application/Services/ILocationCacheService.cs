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

    /// <summary>
    /// Bir şehre ait tüm aktif mahalleleri döner (cache'li, District include).
    /// </summary>
    Task<IReadOnlyList<Neighbourhood>> GetNeighbourhoodsByCityIdAsync(Guid cityId);

    /// <summary>
    /// Mahalle adından ilçeyi bulur. Kullanıcı ilçe yerine mahalle yazdığında fallback olarak kullanılır.
    /// Fuzzy matching ile mahalle eşleştirir ve bağlı olduğu ilçeyi döner.
    /// </summary>
    Task<District?> FindDistrictByNeighbourhoodAsync(Guid cityId, string neighbourhoodInput);

    /// <summary>
    /// İlçe adından şehri bulur. Kullanıcı şehir yerine ilçe yazdığında fallback olarak kullanılır.
    /// Tüm şehirlerdeki ilçeler arasında fuzzy matching yaparak eşleşen ilçeyi ve bağlı şehri döner.
    /// </summary>
    Task<(City City, District District)?> FindCityByDistrictAsync(string districtInput);
}
