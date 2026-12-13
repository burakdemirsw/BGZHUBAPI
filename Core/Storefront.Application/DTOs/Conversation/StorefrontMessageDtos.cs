using System;
using System.Collections.Generic;

namespace Storefront.Application.DTOs.Conversation;

/// <summary>Sohbetteki tek mesajla yapılan işlem (Id sohbet, MessageId mesaj).</summary>
public record StorefrontMessageIdRequest(Guid Id, Guid MessageId);

/// <summary>Ziyaretçinin mesajına emoji bırakır (StorefrontReactions); Emoji boşsa tepki kalkar.</summary>
public record SetStorefrontMessageReactionRequest(Guid Id, Guid MessageId, string? Emoji);

/// <summary>Temsilcinin kendi mesajını düzenlemesi.</summary>
public record EditStorefrontMessageRequest(Guid Id, Guid MessageId, string? Text);

/// <summary>Mesajı yıldızlar (IsStarred true) ya da yıldızını kaldırır.</summary>
public record SetStorefrontMessageStarredRequest(Guid Id, Guid MessageId, bool IsStarred);

/// <summary>Mesajı başka sohbetlere iletir; hedef sohbetlerde temsilci mesajı olarak görünür ve AI durur.</summary>
public record ForwardStorefrontMessageRequest(Guid Id, Guid MessageId, IReadOnlyList<Guid>? TargetIds);

/// <summary>İletilen sohbet sayısı ve iletilemeyenlerin nedeni (süresi dolan, engellenen sohbet).</summary>
public record ForwardStorefrontMessageResponse(int SentCount, IReadOnlyList<string> Errors);

/// <summary>
/// Temsilcinin gönderdiği ürün kartı. ProductId ürünün sitedeki numarasıdır; fiyat ve stok istekte gelmez, siteden canlı
/// okunur. Text isteğe bağlı açıklamadır.
/// </summary>
public record SendStorefrontProductRequest(Guid Id, string? ProductId, string? Text = null, Guid? ClientMessageId = null);

/// <summary>Temsilcinin sesli mesajı: base64 kayıt (WebM / MP4 / OGG) ve süresi.</summary>
public record SendStorefrontVoiceRequest(Guid Id, string? Audio, int? DurationSeconds, Guid? ClientMessageId = null);

/// <summary>Sesli mesaj ayarı: IsEnabled false ise kayıt yazıya dökülemez (gönderilir, metni olmaz).</summary>
public record StorefrontVoiceSettingsResponse(int MaxSeconds, bool IsTranscriptionEnabled);

/// <summary>Toplu işlemler: archive, unarchive, read, unread, ai_pause, ai_resume, assign (AssigneeId boşsa atama kalkar).</summary>
public static class StorefrontBulkActions
{
    public const string Archive = "archive";
    public const string Unarchive = "unarchive";
    public const string Read = "read";
    public const string Unread = "unread";
    public const string AiPause = "ai_pause";
    public const string AiResume = "ai_resume";
    public const string Assign = "assign";
}

/// <summary>Seçilen sohbetlere aynı işlem (StorefrontBulkActions).</summary>
public record StorefrontBulkActionRequest(IReadOnlyList<Guid>? Ids, string? Action, Guid? AssigneeId = null);

/// <summary>İşlemin uygulandığı ve uygulanamadığı (silinmiş, yetkisiz) sohbet sayısı.</summary>
public record StorefrontBulkActionResponse(int UpdatedCount, int FailedCount);

/// <summary>Dışa aktarılacak sohbetler.</summary>
public record ExportStorefrontConversationsRequest(IReadOnlyList<Guid>? Ids);
