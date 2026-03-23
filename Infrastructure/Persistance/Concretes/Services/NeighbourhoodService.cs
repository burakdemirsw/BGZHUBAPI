using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Application.DTOs.Common;
using Application.DTOs.Neighbourhood;
using Application.Helpers;
using Application.Repositories;
using Application.Services;
using Domain.Entities;
using Domain.Exceptions;

namespace Persistance.Concretes.Services;

public class NeighbourhoodService : INeighbourhoodService
{
    private readonly INeighbourhoodRepository _repository;
    private readonly ICityRepository _cityRepository;
    private readonly IDistrictRepository _districtRepository;
    private readonly ILogger<NeighbourhoodService> _logger;

    public NeighbourhoodService(
        INeighbourhoodRepository repository,
        ICityRepository cityRepository,
        IDistrictRepository districtRepository,
        ILogger<NeighbourhoodService> logger)
    {
        _repository = repository;
        _cityRepository = cityRepository;
        _districtRepository = districtRepository;
        _logger = logger;
    }

    public async Task<PagedResult<NeighbourhoodResponse>> GetPagedAsync(PaginationRequest request)
    {
        var query = _repository.GetAll(tracking: false).AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var searchTerm = request.SearchTerm.ToLowerInvariant();
            query = query.Where(x => x.Name.ToLower().Contains(searchTerm));
        }

        var totalCount = await query.CountAsync();

        query = request.SortBy?.ToLowerInvariant() switch
        {
            "name" => request.SortDescending ? query.OrderByDescending(x => x.Name) : query.OrderBy(x => x.Name),
            "createddate" => request.SortDescending ? query.OrderByDescending(x => x.CreatedDate) : query.OrderBy(x => x.CreatedDate),
            _ => query.OrderBy(x => x.Name)
        };

        var items = await query
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => MapToResponse(x))
            .ToListAsync();

        return PagedResult<NeighbourhoodResponse>.Create(items, request.PageNumber, request.PageSize, totalCount);
    }

    public async Task<NeighbourhoodResponse> GetByIdAsync(Guid id)
    {
        var entity = await _repository.GetByIdAsync(id);
        if (entity is null)
            throw AppErrors.NeighbourhoodNotFound;

        return MapToResponse(entity);
    }

    public async Task<List<NeighbourhoodResponse>> GetByDistrictIdAsync(Guid districtId)
    {
        var items = await _repository
            .GetWhere(x => x.DistrictId == districtId && x.IsActive, tracking: false)
            .OrderBy(x => x.Name)
            .ToListAsync();

        return items.Select(MapToResponse).ToList();
    }

    public async Task<NeighbourhoodResponse> CreateAsync(CreateNeighbourhoodRequest request)
    {
        var entity = new Neighbourhood
        {
            Id = Guid.NewGuid(),
            DistrictId = request.DistrictId,
            Name = request.Name,
            IsActive = request.IsActive,
            CreatedDate = DateTime.UtcNow,
            UpdatedDate = DateTime.UtcNow
        };

        await _repository.AddAsync(entity);
        await _repository.SaveChangesAsync();

        return MapToResponse(entity);
    }

    public async Task UpdateAsync(Guid id, UpdateNeighbourhoodRequest request)
    {
        var entity = await _repository.GetByIdAsync(id);
        if (entity is null)
            throw AppErrors.NeighbourhoodNotFound;

        entity.DistrictId = request.DistrictId;
        entity.Name = request.Name;
        entity.IsActive = request.IsActive;
        entity.UpdatedDate = DateTime.UtcNow;

        _repository.Update(entity);
        await _repository.SaveChangesAsync();
    }

    public async Task DeleteAsync(Guid id)
    {
        var entity = await _repository.GetByIdAsync(id);
        if (entity is null)
            throw AppErrors.NeighbourhoodNotFound;

        _repository.Remove(entity);
        await _repository.SaveChangesAsync();
    }

    /// <inheritdoc />
    public async Task<NeighbourhoodImportResult> ImportFromFileAsync(Stream fileStream)
    {
        var errors = new List<string>();
        int totalRows = 0, imported = 0, skipped = 0, failed = 0;

        // 1. Tüm şehirleri ve ilçeleri cache'le (fuzzy match için)
        var allCities = await _cityRepository
            .GetWhere(c => !c.IsBlocked, tracking: false)
            .ToListAsync();

        var cityLookup = allCities
            .Select(c => (c, c.Name))
            .ToList();

        var districtCache = new Dictionary<Guid, List<(District Item, string Name)>>();

        // 2. Mevcut mahalleleri yükle (duplicate kontrolü)
        var existingNeighbourhoods = await _repository
            .GetAll(tracking: false)
            .Select(n => new { n.DistrictId, NormalizedName = n.Name.ToLower() })
            .ToListAsync();

        var existingSet = new HashSet<DistrictNameKey>(
            existingNeighbourhoods.Select(n => new DistrictNameKey(n.DistrictId, n.NormalizedName)),
            new DistrictNameComparer());

        // 3. Dosyayı oku — tüm byte'ları alıp encoding'i çöz
        using var ms = new MemoryStream();
        await fileStream.CopyToAsync(ms);
        var fileBytes = ms.ToArray();
        var fileContent = DecodeContent(fileBytes);
        var lines = fileContent.Split('\n', StringSplitOptions.TrimEntries);

        // Delimiter otomatik algıla (ilk veri satırından)
        var delimiter = DetectDelimiter(lines);

        var batch = new List<Neighbourhood>();
        var now = DateTime.UtcNow;

        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim('\r');

            if (string.IsNullOrWhiteSpace(line))
                continue;

            var parts = line.Split(delimiter, StringSplitOptions.TrimEntries);

            // Başlık satırını atla
            if (parts.Length >= 3 &&
                parts[0].Equals("il", StringComparison.OrdinalIgnoreCase))
                continue;

            totalRows++;

            if (parts.Length < 3)
            {
                failed++;
                errors.Add($"Satır {totalRows}: Geçersiz format (3 sütun bekleniyor, {parts.Length} bulundu).");
                continue;
            }

            var cityName = parts[0].Trim();
            var districtName = parts[1].Trim();
            var neighbourhoodName = parts[2].Trim();

            if (string.IsNullOrWhiteSpace(cityName) ||
                string.IsNullOrWhiteSpace(districtName) ||
                string.IsNullOrWhiteSpace(neighbourhoodName))
            {
                failed++;
                errors.Add($"Satır {totalRows}: Boş alan tespit edildi.");
                continue;
            }

            // Şehir bul (fuzzy)
            var city = TurkishTextHelper.FindBestMatch(cityName, cityLookup, maxDistance: 3);
            if (city is null)
            {
                failed++;
                errors.Add($"Satır {totalRows}: '{cityName}' adlı il bulunamadı.");
                continue;
            }

            // İlçe bul (fuzzy, cache'li)
            if (!districtCache.TryGetValue(city.Id, out var districtList))
            {
                var districts = await _districtRepository
                    .GetWhere(d => !d.IsBlocked && d.CityId == city.Id, tracking: false)
                    .ToListAsync();

                districtList = districts.Select(d => (d, d.Name)).ToList();
                districtCache[city.Id] = districtList;
            }

            var district = TurkishTextHelper.FindBestMatch(districtName, districtList, maxDistance: 3);

            // İlçe adı il adıyla aynıysa "Merkez" ilçesine fallback yap
            if (district is null &&
                string.Equals(
                    TurkishTextHelper.Normalize(districtName),
                    TurkishTextHelper.Normalize(city.Name),
                    StringComparison.Ordinal))
            {
                district = TurkishTextHelper.FindBestMatch("Merkez", districtList, maxDistance: 1);
            }

            // Hâlâ bulunamadıysa yeni ilçe oluştur
            if (district is null)
            {
                var newDistrict = new District
                {
                    Id = Guid.NewGuid(),
                    CityId = city.Id,
                    Name = ToTitleCase(districtName),
                    IsBlocked = false,
                    CreatedDate = now,
                    UpdatedDate = now
                };

                await _districtRepository.AddAsync(newDistrict);
                await _districtRepository.SaveChangesAsync();

                district = newDistrict;
                districtList.Add((newDistrict, newDistrict.Name));

                _logger.LogInformation(
                    "Yeni ilçe oluşturuldu: {DistrictName} ({CityName})",
                    newDistrict.Name, city.Name);
            }

            // Duplicate kontrolü
            var normalizedNeighbourhoodName = neighbourhoodName.ToLower(new CultureInfo("tr-TR"));
            if (existingSet.Contains(new DistrictNameKey(district.Id, normalizedNeighbourhoodName)))
            {
                skipped++;
                continue;
            }

            // Yeni kaydı batch'e ekle
            batch.Add(new Neighbourhood
            {
                Id = Guid.NewGuid(),
                DistrictId = district.Id,
                Name = ToTitleCase(neighbourhoodName),
                IsActive = true,
                CreatedDate = now,
                UpdatedDate = now
            });

            existingSet.Add(new DistrictNameKey(district.Id, normalizedNeighbourhoodName));
            imported++;

            // Her 500 kayıtta bir kaydet
            if (batch.Count >= 500)
            {
                await _repository.AddRangeAsync(batch);
                await _repository.SaveChangesAsync();
                batch.Clear();
            }
        }

        // Kalan kayıtları kaydet
        if (batch.Count > 0)
        {
            await _repository.AddRangeAsync(batch);
            await _repository.SaveChangesAsync();
        }

        _logger.LogInformation(
            "Mahalle import tamamlandı: Toplam={Total}, Eklenen={Imported}, Atlanan={Skipped}, Hatalı={Failed}",
            totalRows, imported, skipped, failed);

        return new NeighbourhoodImportResult(totalRows, imported, skipped, failed, errors);
    }

    private static NeighbourhoodResponse MapToResponse(Neighbourhood x)
    {
        return new NeighbourhoodResponse(
            x.Id, x.DistrictId, x.Name, x.IsActive,
            x.CreatedDate, x.UpdatedDate);
    }

    /// <summary>
    /// Mahalle adını baş harfi büyük formata çevirir.
    /// "boztahta" → "Boztahta", "büyüksofulu" → "Büyüksofulu"
    /// </summary>
    private static string ToTitleCase(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return input;

        var culture = new CultureInfo("tr-TR");
        return culture.TextInfo.ToTitleCase(input.ToLower(culture));
    }

    /// <summary>
    /// Byte array'den metin çözer. Binary Excel dosyalarını reddeder.
    /// BOM varsa ona göre, yoksa null byte örneklemesi ile UTF-16 veya UTF-8 dener.
    /// </summary>
    private static string DecodeContent(byte[] bytes)
    {
        // Binary Excel formatlarını reddet
        if (bytes.Length >= 8 &&
            bytes[0] == 0xD0 && bytes[1] == 0xCF && bytes[2] == 0x11 && bytes[3] == 0xE0 &&
            bytes[4] == 0xA1 && bytes[5] == 0xB1 && bytes[6] == 0x1A && bytes[7] == 0xE1)
            throw AppErrors.UnsupportedFileFormat;

        if (bytes.Length >= 4 &&
            bytes[0] == 0x50 && bytes[1] == 0x4B && bytes[2] == 0x03 && bytes[3] == 0x04)
            throw AppErrors.UnsupportedFileFormat;

        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);

        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);

        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);

        // Null byte örneklemesi ile UTF-16 tespiti
        var sampleSize = Math.Min(bytes.Length, 100);
        var nullCount = 0;
        for (var i = 0; i < sampleSize; i++)
        {
            if (bytes[i] == 0x00) nullCount++;
        }

        if (nullCount > sampleSize / 4)
            return Encoding.Unicode.GetString(bytes);

        return Encoding.UTF8.GetString(bytes);
    }

    /// <summary>
    /// İlk anlamlı satırdan delimiter algılar: tab, virgül veya noktalı virgül.
    /// </summary>
    private static char DetectDelimiter(string[] lines)
    {
        foreach (var line in lines)
        {
            var trimmed = line.Trim('\r');
            if (string.IsNullOrWhiteSpace(trimmed))
                continue;

            if (trimmed.Contains('\t'))
                return '\t';

            if (trimmed.Contains(';'))
                return ';';

            if (trimmed.Contains(','))
                return ',';

            break;
        }

        return '\t';
    }

    private sealed record DistrictNameKey(Guid DistrictId, string NormalizedName);

    private sealed class DistrictNameComparer : IEqualityComparer<DistrictNameKey>
    {
        public bool Equals(DistrictNameKey? x, DistrictNameKey? y)
        {
            if (x is null || y is null) return false;
            return x.DistrictId == y.DistrictId &&
                   string.Equals(x.NormalizedName, y.NormalizedName, StringComparison.OrdinalIgnoreCase);
        }

        public int GetHashCode(DistrictNameKey obj)
        {
            return HashCode.Combine(obj.DistrictId, obj.NormalizedName.ToLowerInvariant());
        }
    }
}
