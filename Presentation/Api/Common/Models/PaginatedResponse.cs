namespace Api.Common.Models;

/// <summary>
/// Generic sayfalı yanıt wrapper'ı.
/// </summary>
public class PaginatedResponse<T>
{
    /// <summary>
    /// Sayfa verileri.
    /// </summary>
    public List<T> Items { get; set; } = [];

    /// <summary>
    /// Toplam kayıt sayısı.
    /// </summary>
    public int TotalCount { get; set; }

    /// <summary>
    /// Mevcut sayfa numarası.
    /// </summary>
    public int Page { get; set; }

    /// <summary>
    /// Sayfa başına kayıt sayısı.
    /// </summary>
    public int PageSize { get; set; }

    /// <summary>
    /// Toplam sayfa sayısı.
    /// </summary>
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);

    /// <summary>
    /// Sonraki sayfa var mı?
    /// </summary>
    public bool HasNextPage => Page < TotalPages;

    /// <summary>
    /// Önceki sayfa var mı?
    /// </summary>
    public bool HasPreviousPage => Page > 1;

    /// <summary>
    /// Boş sayfalı yanıt oluşturur.
    /// </summary>
    public static PaginatedResponse<T> Empty(int page = 1, int pageSize = 10)
    {
        return new PaginatedResponse<T>
        {
            Items = [],
            TotalCount = 0,
            Page = page,
            PageSize = pageSize
        };
    }

    /// <summary>
    /// Sayfalı yanıt oluşturur.
    /// </summary>
    public static PaginatedResponse<T> Create(List<T> items, int totalCount, int page, int pageSize)
    {
        return new PaginatedResponse<T>
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize
        };
    }
}
