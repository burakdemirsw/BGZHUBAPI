namespace Application.DTOs.Address;

public record CreateCountryRequest(
    string Name,
    string Code,
    string PhoneCode);
