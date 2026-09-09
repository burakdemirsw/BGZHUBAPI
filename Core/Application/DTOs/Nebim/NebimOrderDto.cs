namespace Application.DTOs.Nebim;

/// <summary>
/// Nebim ERP trOrderHeader + cdCurrAccDesc join sonucu.
/// </summary>
public sealed class NebimOrderDto
{
    public string? NebimOrderNumber { get; set; }
    public System.DateTime? OrderDate { get; set; }
    public System.TimeSpan? OrderTime { get; set; }
    public string? CurrAccCode { get; set; }
    public string? CurrAccDescription { get; set; }
}

/// <summary>
/// GetNebimOrder tool argümanları.
/// </summary>
public sealed class GetNebimOrderArgs
{
    /// <summary>Sipariş numarası veya belge numarası.</summary>
    public string? Search { get; set; }
}
