#nullable enable

using System;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// AI Sohbet'ten giden mailin kaydı: cevabın altındaki "Mail ile gönder" düğmesi ya da sohbette AI'ya yazdırılan mail
    /// (<c>send_mail</c>). Mailin metni saklanmaz. Şirketin günlük mail sınırı bu kayıtlar ve rapor gönderimleri
    /// (<see cref="AiReportDelivery"/>) birlikte sayılarak uygulanır.
    /// </summary>
    public class AiChatMail : BaseEntity
    {
        public Guid CompanyId { get; set; }
        public Guid UserId { get; set; }
        public Guid ConversationId { get; set; }

        /// <summary>Maille gönderilen AI cevabı; AI'nın yazdığı mailde null.</summary>
        public Guid? MessageId { get; set; }

        /// <summary><c>answer</c> (cevabın altındaki düğme) ya da <c>chat</c> (sohbette AI'ya yazdırılan mail).</summary>
        public string Kind { get; set; } = string.Empty;

        public string Subject { get; set; } = string.Empty;

        /// <summary><c>sent</c>, <c>partial</c> ya da <c>failed</c>.</summary>
        public string Status { get; set; } = string.Empty;

        /// <summary>Alıcı adresleri, virgülle.</summary>
        public string Recipients { get; set; } = string.Empty;

        /// <summary>Ulaştırılan mail adedi; günlük sınır bundan sayılır.</summary>
        public int SentCount { get; set; }

        /// <summary>Cevaptaki liste Excel olarak eklendi.</summary>
        public bool HasAttachment { get; set; }

        public string? ErrorMessage { get; set; }
    }
}
