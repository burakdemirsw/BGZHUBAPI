namespace ExternalServices.Ticimax.Models;

/// <summary>
/// Ticimax ürün modeli.
/// </summary>
public class TicimaxProduct
{
    public int Id { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public decimal? DiscountedPrice { get; set; }
    public int StockQuantity { get; set; }
    public string? Barcode { get; set; }
    public string? Brand { get; set; }
    public string? Category { get; set; }
    public string? ImageUrl { get; set; }
    public List<string>? AdditionalImages { get; set; }
    public bool IsActive { get; set; }
    public DateTime? CreatedDate { get; set; }
    public DateTime? UpdatedDate { get; set; }
}

/// <summary>
/// Ticimax sipariş modeli.
/// </summary>
public class TicimaxOrder
{
    public int Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public decimal? DiscountAmount { get; set; }
    public decimal? ShippingAmount { get; set; }
    public string? PaymentType { get; set; }
    public string? CargoCompany { get; set; }
    public string? TrackingNumber { get; set; }
    public TicimaxCustomer? Customer { get; set; }
    public List<TicimaxOrderItem>? Items { get; set; }
    public TicimaxAddress? ShippingAddress { get; set; }
    public TicimaxAddress? BillingAddress { get; set; }
    public DateTime OrderDate { get; set; }
    public DateTime? UpdatedDate { get; set; }
}

/// <summary>
/// Ticimax sipariş satırı.
/// </summary>
public class TicimaxOrderItem
{
    public int ProductId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TotalPrice { get; set; }
}

/// <summary>
/// Ticimax müşteri modeli.
/// </summary>
public class TicimaxCustomer
{
    public int Id { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? TcNo { get; set; }
}

/// <summary>
/// Ticimax adres modeli.
/// </summary>
public class TicimaxAddress
{
    public string? AddressLine { get; set; }
    public string? City { get; set; }
    public string? District { get; set; }
    public string? PostalCode { get; set; }
    public string? Country { get; set; }
}

/// <summary>
/// Ticimax kategori modeli.
/// </summary>
public class TicimaxCategory
{
    public int Id { get; set; }
    public int? ParentId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; }
}

/// <summary>
/// Ticimax marka modeli.
/// </summary>
public class TicimaxBrand
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public bool IsActive { get; set; }
}
