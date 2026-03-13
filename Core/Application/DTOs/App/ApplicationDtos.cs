using System;

namespace Application.DTOs.App;

public record ApplicationResponse(
    Guid Id,
    string ApplicationDescription,
    DateTime CreatedDate,
    DateTime UpdatedDate);

public record CreateApplicationRequest(
    string ApplicationDescription);

public record UpdateApplicationRequest(
    string ApplicationDescription);
