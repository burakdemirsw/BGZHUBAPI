using System;

namespace Domain.Enums;

/// <summary>
/// Sabit ConversationType kayıtlarının ID'leri.
/// Bu değerler DB'deki ConversationTypes tablosundaki seed data ile eşleşmelidir.
/// </summary>
public static class ConversationTypeDefaults
{
    /// <summary>
    /// Test konuşma türü.
    /// </summary>
    public static readonly Guid Test = Guid.Parse("FE296E6D-20A1-4435-ABE1-9C6D30116704");

    /// <summary>
    /// Sosyal medya konuşma türü.
    /// </summary>
    public static readonly Guid SocialMedia = Guid.Parse("990DB085-96A4-49FA-ADED-F934B450B3D4");

    public static readonly Guid Trendyol = Guid.Parse("D4A13A08-777F-4F04-995B-5E57A46BE8BB");
}
