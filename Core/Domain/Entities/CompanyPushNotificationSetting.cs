#nullable enable

using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>Şirketin bir bildirim tipindeki seçimi: bildirim, mail ve SMS açık / kapalı, (tipin ayarı varsa) ayar değeri.</summary>
    public class CompanyPushNotificationSetting : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public Guid TypeId { get; set; }
        public bool IsEnabled { get; set; }

        /// <summary>Aynı haber alıcılara mail olarak da gider (yalnız maili olan tipte); bildirim kapalıyken de geçerlidir.</summary>
        public bool IsEmailEnabled { get; set; }

        /// <summary>Aynı haber alıcılara SMS olarak da gider (yalnız SMS'i olan tipte); bildirim kapalıyken de geçerlidir.</summary>
        public bool IsSmsEnabled { get; set; }

        /// <summary>Tipin ayarının değeri; boşsa tipin varsayılanı.</summary>
        public int? ParameterValue { get; set; }

        public Guid? UpdatedByUserId { get; set; }

        public virtual PushNotificationType Type { get; set; } = null!;
    }
}
