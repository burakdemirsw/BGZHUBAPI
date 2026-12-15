using System;

namespace Ai.Application.DTOs.Chat;

/// <summary>Kullanıcının sohbet listesindeki bölümü.</summary>
public record ConversationSectionResponse(Guid Id, string Name);

public record SaveConversationSectionRequest(string? Name);

/// <param name="SectionId">Boşsa sohbet bölümden çıkarılır.</param>
public record MoveConversationRequest(Guid? SectionId);

/// <param name="Title">Boşsa sohbet yeniden ilk sorusuyla (müşteri sohbetinde müşterinin adıyla) anılır.</param>
public record RenameConversationRequest(string? Title);
