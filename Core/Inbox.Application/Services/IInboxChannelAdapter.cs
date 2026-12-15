using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Inbox.Application.DTOs;
using Inbox.Domain.Exceptions;

namespace Inbox.Application.Services;

/// <summary>
/// Bir kaynağı (pazaryeri soruları, site sohbeti) Mesaj Merkezi'ne bağlayan adaptör. Yeni kanal eklemek bu arayüzün bir
/// uygulamasını kaydetmektir. Giden işlemler kaynağın kendi servisinden geçer: kuralları, bildirimleri ve kayıtları aynı
/// kalır. Kanalın desteklemediği işlem varsayılan olarak INBOX_005 fırlatır.
/// </summary>
public interface IInboxChannelAdapter
{
    /// <summary>InboxCodes.Sources değeri.</summary>
    string SourceCode { get; }

    /// <summary>Kanalın ait olduğu uygulama (abonelik kontrolü).</summary>
    string AppCode { get; }

    /// <summary>Kanalın kendi ekranının menü adresi; bu menüyü görmeyen kullanıcı konuşmalarını da göremez.</summary>
    string MenuUrl { get; }

    /// <summary>Kanal simgesi (Font Awesome sınıfı).</summary>
    string Icon { get; }

    /// <summary>Konuşmaların türü (InboxCodes.ConversationTypes): tek soru ya da karşılıklı yazışma.</summary>
    byte ConversationTypeCode { get; }

    InboxChannelCapabilities GetCapabilities(string channelCode);

    /// <summary>since'ten sonra güncellenen kayıtlar, eskiden yeniye, en fazla take kadar (since null: baştan).</summary>
    Task<IReadOnlyList<InboxSourceChange>> GetChangesAsync(DateTime? since, int take, CancellationToken cancellationToken = default);

    /// <summary>Tam olarak bu tarihte güncellenen kayıtlar; toplu yazılan kayıtlar sayfa sınırında bölünmesin diye okunur.</summary>
    Task<IReadOnlyList<InboxSourceChange>> GetChangesAtAsync(DateTime updatedDate, CancellationToken cancellationToken = default);

    /// <summary>Kaydın güncel hâli; kayıt yoksa ya da henüz mesajı yoksa null.</summary>
    Task<InboxConversationSnapshot?> ReadAsync(Guid sourceId, CancellationToken cancellationToken = default);

    /// <summary>Cevap yazılabilir mi, ürün / müşteri / sepet bilgisi ve bekleyen AI taslağı.</summary>
    Task<InboxConversationContext> GetContextAsync(Guid userId, Guid sourceId, CancellationToken cancellationToken = default);

    Task SendAsync(Guid userId, Guid sourceId, InboxOutgoingMessage message, CancellationToken cancellationToken = default);

    /// <summary>Değişikliği kaynakta yapar. Kaynak bu durumu tutmuyorsa false döner, Mesaj Merkezi kendi satırına yazar.</summary>
    Task<bool> ChangeStateAsync(Guid userId, Guid sourceId, InboxStateChange change, CancellationToken cancellationToken = default)
        => Task.FromResult(false);

    Task DeleteMessageAsync(Guid userId, Guid sourceId, Guid messageId, CancellationToken cancellationToken = default)
        => throw InboxErrors.NotSupported("Bu kanal");

    Task NotifyTypingAsync(Guid userId, Guid sourceId, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    Task<InboxDraftResponse> CreateDraftAsync(Guid userId, Guid sourceId, CancellationToken cancellationToken = default)
        => throw InboxErrors.NotSupported("Bu kanal");
}
