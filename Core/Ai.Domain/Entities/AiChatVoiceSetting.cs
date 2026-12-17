#nullable enable

using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// Şirketin AI Sohbet'teki ses ayarı (AI Sohbet Ayarları → Sesli Sohbet): şirket başına tek satır. Satır yoksa sesli sohbet
    /// ve sesle yazma açıktır, ses ve süre genel ayardandır (appsettings → <c>AiChatVoice:Live</c>).
    /// </summary>
    public class AiChatVoiceSetting : BaseEntity
    {
        public Guid CompanyId { get; set; }

        /// <summary>Canlı sesli sohbet (ChatGPT'deki gibi konuşma) açık mı.</summary>
        public bool IsLiveEnabled { get; set; } = true;

        /// <summary>Sesle yazma (konuşulanı yazı kutusuna yazma) açık mı.</summary>
        public bool IsDictationEnabled { get; set; } = true;

        /// <summary>Kullanıcı kendi sesini seçmediyse konuşan ses; boşsa ya da artık seçilemiyorsa genel ayarın sesi.</summary>
        public string? Voice { get; set; }

        /// <summary>Bir görüşmenin en uzun süresi (dakika); boşsa genel ayar. Genel ayardan uzun olamaz.</summary>
        public int? MaxMinutes { get; set; }

        public virtual Company Company { get; set; } = null!;
    }
}
