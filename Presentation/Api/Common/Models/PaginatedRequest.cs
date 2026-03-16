namespace Api.Common.Models;

/// <summary>
/// Sayfalama için standart istek parametreleri.
/// </summary>
public class PaginatedRequest
{
    private int _page = 1;
    private int _pageSize = 10;

    /// <summary>
    /// Sayfa numarası (1'den başlar).
    /// </summary>
    public int Page
    {
        get => _page;
        set => _page = value < 1 ? 1 : value;
    }

    /// <summary>
    /// Sayfa başına kayıt sayısı (max 100).
    /// </summary>
    public int PageSize
    {
        get => _pageSize;
        set => _pageSize = value < 1 ? 10 : (value > 100 ? 100 : value);
    }

    /// <summary>
    /// Skip değerini hesaplar.
    /// </summary>
    public int Skip => (Page - 1) * PageSize;
}
