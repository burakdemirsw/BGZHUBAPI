using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Inbox.Application.DTOs;

namespace Inbox.Application.Services;

/// <summary>
/// Mesaj Merkezi ekranı: bütün kanalların konuşmalarını listeler, okur ve cevaplar. Şirket oturumdaki kullanıcıdan çözülür;
/// başka şirketin ya da kullanıcının göremediği kanalın konuşması bulunamadı (INBOX_002) sayılır.
/// </summary>
public interface IInboxService
{
    /// <summary>Kullanıcının görebildiği hesaplar, yetenekleri ve sayıları.</summary>
    Task<List<InboxChannelResponse>> GetChannelsAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<InboxConversationListResponse> GetListAsync(Guid userId, InboxConversationListRequest request, CancellationToken cancellationToken = default);

    /// <summary>Konuşmanın mesajları, kanaldan okunan güncel bilgisi ve kişinin başka konuşmaları. Okundu işaretlemez.</summary>
    Task<InboxConversationDetailResponse> GetDetailAsync(Guid userId, InboxConversationIdRequest request, CancellationToken cancellationToken = default);

    /// <summary>Cevabı konuşmanın geldiği hesaptan gönderir, güncel detayı döner.</summary>
    Task<InboxConversationDetailResponse> SendAsync(Guid userId, SendInboxMessageRequest request, InboxOutgoingFile? file = null, CancellationToken cancellationToken = default);

    Task<InboxConversationDetailResponse> DeleteMessageAsync(Guid userId, DeleteInboxMessageRequest request, CancellationToken cancellationToken = default);

    /// <summary>Okundu, okunmadı, atama, arşiv, sabitleme ve AI durdurma.</summary>
    Task<InboxConversationListItemResponse> ChangeStateAsync(Guid userId, Guid conversationId, InboxStateChange change, CancellationToken cancellationToken = default);

    /// <summary>AI ile cevap taslağı; gönderilmez.</summary>
    Task<InboxDraftResponse> CreateDraftAsync(Guid userId, InboxConversationIdRequest request, CancellationToken cancellationToken = default);

    Task NotifyTypingAsync(Guid userId, InboxConversationIdRequest request, CancellationToken cancellationToken = default);

    Task<List<InboxAssigneeResponse>> GetAssigneesAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Konuşmanın uygulamasındaki aktif hazır cevaplar; uygulamada hazır cevap kullanılmıyorsa boş liste.</summary>
    Task<IReadOnlyList<InboxQuickReplyResponse>> GetQuickRepliesAsync(Guid userId, InboxConversationIdRequest request, CancellationToken cancellationToken = default);

    /// <summary>Canlı bildirim grubunun şirketi (InboxHub bağlanırken); kullanıcı şirketsizse null.</summary>
    Task<Guid?> GetCompanyIdAsync(Guid userId, CancellationToken cancellationToken = default);
}

/// <summary>Kaynak kaydı Mesaj Merkezi tablolarına işler. Aynı kaydın yeniden işlenmesi zararsızdır.</summary>
public interface IInboxProjector
{
    /// <summary>Kaydı okur ve yazar; değişiklik olduysa ne değiştiğini, olmadıysa ya da kayıt yoksa null döner.</summary>
    Task<InboxProjectionResult?> ProjectAsync(string sourceCode, Guid sourceId, CancellationToken cancellationToken = default);
}

/// <param name="TypeCode">InboxCodes.ConversationTypes değeri.</param>
/// <param name="HasNewCustomerMessage">Müşteriden yeni mesaj eklendi.</param>
/// <param name="LastMessageDate">Konuşmanın son mesajı; eski kaydın ilk aktarımı bildirilmesin diye bakılır.</param>
public sealed record InboxProjectionResult(Guid CompanyId, Guid ConversationId, byte TypeCode, bool HasNewMessage, bool HasNewCustomerMessage, bool IsMuted, DateTime? LastMessageDate);

/// <summary>
/// Kaynakta değişen kayıtların sırası. Yazmak beklemez ve hata fırlatmaz: kaynağın işi Mesaj Merkezi yüzünden yavaşlamaz,
/// bozulmaz. Uygulama kapanınca sıradakiler kaybolur; eşitleme işi (INBOX_SYNC) onları yakalar.
/// </summary>
public interface IInboxProjectionQueue
{
    void Enqueue(string sourceCode, Guid sourceId);

    /// <summary>Müşteri yazıyor: kaydedilmez, yalnız açık ekranlara iletilir.</summary>
    void EnqueueTyping(Guid companyId, Guid conversationId);

    IAsyncEnumerable<InboxQueueItem> ReadAllAsync(CancellationToken cancellationToken);
}

/// <summary>TypingCompanyId doluysa yalnız "yazıyor" bildirimidir.</summary>
public sealed record InboxQueueItem(string SourceCode, Guid SourceId, Guid? TypingCompanyId = null);

/// <summary>Değişikliği şirketin açık Mesaj Merkezi ekranlarına iletir (Api katmanında SignalR ile). Hata fırlatmaz.</summary>
public interface IInboxNotifier
{
    Task NotifyAsync(Guid companyId, InboxActivityNotification notification);
}
