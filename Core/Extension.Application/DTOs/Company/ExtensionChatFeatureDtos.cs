using System;
using System.Collections.Generic;

namespace Extension.Application.DTOs.Company;

/// <summary>Eklentiyle AI Sohbet'te yapılabilen tek iş.</summary>
public record ExtensionChatFeatureResponse(
    Guid Id,
    Guid ExtensionId,
    string Title,
    string ExamplePrompt,
    bool IsAction,
    int SortOrder,
    bool IsActive,
    DateTime CreatedDate,
    DateTime UpdatedDate);

/// <summary>Bir eklentinin AI Sohbet özeti, notu ve özellikleri (pasif özellikler dahil, sıralı).</summary>
public record ExtensionChatCapabilitiesResponse(
    Guid ExtensionId,
    string ExtensionCode,
    string ExtensionName,
    string CategoryCode,
    string? CategoryName,
    string? Mention,
    string? PhotoUrl,
    bool IsExtensionActive,
    string? ChatSummary,
    string? ChatNote,
    List<ExtensionChatFeatureResponse> Features);

/// <summary>Özellik ekler; SortOrder boşsa eklentinin özelliklerinin sonuna (10'ar arayla) eklenir.</summary>
public record CreateExtensionChatFeatureRequest(
    Guid ExtensionId,
    string Title,
    string ExamplePrompt,
    bool IsAction,
    int? SortOrder,
    bool IsActive = true);

public record UpdateExtensionChatFeatureRequest(
    Guid Id,
    Guid ExtensionId,
    string Title,
    string ExamplePrompt,
    bool IsAction,
    int SortOrder,
    bool IsActive);

public record ExtensionChatFeatureIdRequest(Guid Id);

/// <summary>Eklentinin AI Sohbet özeti ve notu; boş değer alanı temizler.</summary>
public record UpdateExtensionChatSummaryRequest(
    Guid ExtensionId,
    string? ChatSummary,
    string? ChatNote);
