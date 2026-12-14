using System;
using Storefront.Application.DTOs.Widget;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;
using Storefront.Persistance.Concretes.Services.Common;

namespace Storefront.Persistance.Concretes.Services.OperatorRequest;

/// <summary>İdare etme modunun ayarı, hazır metni ve mesajın ne zaman yazılacağı.</summary>
internal static class StorefrontOperatorWaitRules
{
    private const int MinMinutes = 5;
    private const int MaxMinutes = 240;
    private const int MaxMessageLength = 300;
    /// <summary>Yalnız gerçeği söyler (talep iletildi); cevabın ne zaman geleceğine söz vermez. Ayar ekranı aynı metni örnek gösterir.</summary>
    private const string DefaultMessage = "Selamlar efendim, talebiniz yetkilimize iletildi, bilginiz olsun. Cevabı bu sohbete yazılacak.";

    public static StorefrontOperatorWaitSettings ToSettings(StorefrontWidget widget)
        => new(widget.IsOperatorWaitMessageEnabled, widget.OperatorWaitMinutes, widget.OperatorWaitMessage);

    /// <summary>Panelden gelen ayarı doğrulayıp widget'a yazar.</summary>
    public static void Apply(StorefrontWidget widget, StorefrontOperatorWaitSettings settings)
    {
        if (settings.Minutes is < MinMinutes or > MaxMinutes)
            throw StorefrontErrors.OperatorWaitMinutesInvalid(MinMinutes, MaxMinutes);
        var message = settings.Message?.Trim();
        if (message?.Length > MaxMessageLength)
            throw StorefrontErrors.OperatorWaitMessageTooLong(MaxMessageLength);

        widget.IsOperatorWaitMessageEnabled = settings.IsEnabled;
        widget.OperatorWaitMinutes = settings.Minutes;
        widget.OperatorWaitMessage = string.IsNullOrEmpty(message) ? null : message;
    }

    /// <summary>
    /// Şimdi bildirilen talep için mesajın yazılacağı an (UTC); mod kapalıysa null. Mağazanın mesai saatleri varsa süre mesai
    /// içinde sayılır: gece bildirilen talebe cevap verilmemesi normaldir.
    /// </summary>
    public static DateTime? GetDueDate(StorefrontWidget widget, DateTime utcNow)
    {
        if (!widget.IsOperatorWaitMessageEnabled)
            return null;

        var wait = TimeSpan.FromMinutes(widget.OperatorWaitMinutes);
        return StorefrontWorkingHours.For(widget)?.AddWorkingTime(utcNow, wait) ?? utcNow + wait;
    }

    public static string GetMessage(StorefrontWidget widget)
        => string.IsNullOrWhiteSpace(widget.OperatorWaitMessage) ? DefaultMessage : widget.OperatorWaitMessage;
}
