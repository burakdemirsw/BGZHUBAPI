#nullable enable

using System;
using System.Collections.Generic;

namespace Ai.Application.DTOs.KnowledgeBase;

/// <summary>
/// Hafıza kaydının kapsamı (dbo.KnowledgeBaseEntries.MemoryScope). Firma hafızası firmadaki herkesin sorularında, kişisel
/// hafıza yalnız sahibinin sorularında geçer.
/// </summary>
public static class AiMemoryScopes
{
    /// <summary>Firmanın verisine, hesaplarına, kodlarına ilişkin karar; firmadaki herkese geçer.</summary>
    public const string Company = "company";

    /// <summary>Kişinin tercihi (biçim, üslup, sık baktığı şey); yalnız ona geçer.</summary>
    public const string Personal = "personal";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal) { Company, Personal };
}

/// <summary>Hafızası olan uygulamalar; listede olmayan uygulamada hafıza yazılmaz.</summary>
public static class AiMemoryApps
{
    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal) { KnowledgeBaseApps.AiChat };
}

/// <summary>Uygulamanın hafıza listesi isteği.</summary>
public sealed record AiMemoryAppRequest(string AppCode);

/// <summary>
/// Hafıza kaydı. CreatedByName: kaydı yazdıran kullanıcının adı (bilinmiyorsa null). ConversationId: kaydın çıktığı AI Sohbet
/// sohbeti.
/// </summary>
public sealed record AiMemoryResponse(
    Guid Id,
    string AppCode,
    string Scope,
    string Title,
    string Content,
    string? Reason,
    bool IsActive,
    string? CreatedByName,
    Guid? ConversationId,
    DateTime CreatedDate,
    DateTime UpdatedDate);

/// <summary>Kaydı günceller; uygulaması ve kapsamı değişmez.</summary>
public sealed record UpdateAiMemoryRequest(string? Title, string? Content, string? Reason, bool IsActive);

/// <summary>AI'a verilecek aktif hafıza kaydı.</summary>
public sealed record AiMemoryPromptEntry(string Scope, string Title, string Content, string? Reason, DateTime UpdatedDate);

/// <summary>Sohbetten yazılan hafıza kaydı; aynı kapsamda aynı başlıkta kayıt varsa o güncellenir.</summary>
public sealed record SaveAiMemoryCommand(
    Guid UserId,
    string AppCode,
    string? Scope,
    string? Title,
    string? Content,
    string? Reason,
    Guid? ConversationId);

/// <param name="Memory">Yazılan kayıt.</param>
/// <param name="IsUpdate">Aynı başlıktaki kayıt güncellendi; yeni kayıt açılmadı.</param>
public sealed record AiMemorySaveResult(AiMemoryResponse Memory, bool IsUpdate);

/// <summary>Sohbetten silinen hafıza kaydı (kapsam + başlıkla bulunur).</summary>
public sealed record ForgetAiMemoryCommand(Guid UserId, string AppCode, string? Scope, string? Title);
