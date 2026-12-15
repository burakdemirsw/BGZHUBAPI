using System;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// AI Sohbet'te soruya eklenen dosya ya da resim. Dosya soru gönderilmeden yüklenir; gönderilene kadar ConversationId ve
    /// MessageId boştur. Dosyanın metni saklanmaz, gerektikçe dosyadan çıkarılır.
    /// </summary>
    public class AiChatAttachment : BaseEntity
    {
        public Guid CompanyId { get; set; }

        /// <summary>Yükleyen; göndermediği eki yalnız o kullanabilir ve silebilir.</summary>
        public Guid UserId { get; set; }
        public Guid? ConversationId { get; set; }
        public Guid? MessageId { get; set; }

        /// <summary>Ekranda görünen ad.</summary>
        public string FileName { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;

        /// <summary>Dosyanın türü (AiChatFileKinds).</summary>
        public string Kind { get; set; } = string.Empty;
        public long FileSize { get; set; }

        /// <summary>Dosya saklama servisindeki kimliği (IFileUploadService).</summary>
        public string FileId { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;

        /// <summary>PDF'te sayfa, Excel'de çalışma sayfası sayısı; diğerlerinde boş.</summary>
        public int? PageCount { get; set; }

        /// <summary>Dosyadan çıkarılan metnin satır sayısı; resimde ve taranmış PDF'te 0.</summary>
        public int LineCount { get; set; }
    }
}
