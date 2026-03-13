namespace Application.DTOs.Address;

public record UpdateCountryRequest(
    string Name,
    string Code,
    string PhoneCode,
    bool IsBlocked);
