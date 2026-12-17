using System;

namespace Extension.Application.DTOs.Cargo;

/// <summary>Sitedeki kargo firmasının eşlendiği uygulama kargosu.</summary>
/// <param name="ExtensionId">dbo.ExtensionDefinitions.Id.</param>
/// <param name="ProviderCode">Eklentinin kodu (<c>ExtensionDefinitions.Code</c>; <c>CargoProviderCodes.Resolve</c> ile okunur).</param>
/// <param name="Name">Eklentinin adı.</param>
public sealed record SiteCargoMatch(Guid ExtensionId, string ProviderCode, string Name);
