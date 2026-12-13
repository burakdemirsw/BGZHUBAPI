#nullable enable
using System;
using System.Collections.Generic;

namespace Application.DTOs.NotificationInbox;

/// <summary>Zil simgesinin listesi: en yeni bildirimler ve okunmamışların toplam sayısı.</summary>
public record NotificationInboxResponse(List<NotificationInboxItemResponse> Items, int UnreadCount);

/// <summary>Kullanıcıya gelen bildirim. <see cref="Url"/>: dokununca açılan sayfa; <see cref="CreatedDate"/> UTC'dir.</summary>
public record NotificationInboxItemResponse(Guid Id, string Title, string? Body, string Url, bool IsRead, DateTime CreatedDate);

/// <summary>Okundu işaretlenecek bildirim.</summary>
public record MarkNotificationReadRequest(Guid Id);
