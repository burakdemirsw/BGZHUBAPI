using System;
using CartReminder.Application.DTOs;
using CartReminder.Domain.Constants;
using CartReminder.Domain.Entities;
using CartReminder.Persistance.Concretes.Services.Common;

namespace CartReminder.Persistance.Concretes.Services.Dispatch;

/// <summary>Siteden okunan siparişten bekleyen hatırlatma kaydı üretir.</summary>
internal static class CartReminderMessageFactory
{
    public static CartReminderMessage Create(CartReminderTarget target, CartReminderSourceOrder order, DateTime sendAfter, DateTime now, bool isManual = false) => new()
    {
        Id = Guid.NewGuid(),
        CompanyId = target.CompanyId,
        SourceCompanyExtensionId = target.SourceCompanyExtensionId,
        OrderNumber = order.OrderNumber,
        DisplayNumber = CartReminderText.Fit(order.DisplayNumber, 100),
        OrderDate = order.OrderDateUtc,
        OrderAmount = order.OrderAmount,
        CurrencyCode = CartReminderText.Fit(order.CurrencyCode, 10),
        CustomerCode = order.CustomerCode,
        CustomerName = CartReminderText.Fit(order.CustomerName, 200),
        PhoneNumber = CartReminderPhoneNumber.Normalize(order.PhoneNumber),
        StatusCode = CartReminderCodes.MessageStatuses.Waiting,
        IsManual = isManual,
        SendAfterDate = sendAfter,
        CreatedDate = now,
        UpdatedDate = now,
    };
}
