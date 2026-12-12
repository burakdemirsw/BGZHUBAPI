#nullable enable

using System;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Bir client ya da API sürümünün müşteriye yönelik değişiklik notu (dbo.ReleaseNotes). Yayın aracı notları
    /// dosyalardan (v&lt;sürüm&gt;.txt) yazar; Sistem Yöneticisi panelden ekleyip düzeltebilir.
    /// </summary>
    public class ReleaseNote : BaseEntity
    {
        /// <summary>
        /// Notun ait olduğu uygulama: "Client" ya da "Api" (ReleaseNoteTargets).
        /// </summary>
        public string Target { get; set; } = string.Empty;

        /// <summary>
        /// Sürüm numarası (ör. 1.0.0.12).
        /// </summary>
        public string Version { get; set; } = string.Empty;

        /// <summary>
        /// Sürümün build tarihi.
        /// </summary>
        public DateTime? ReleaseDate { get; set; }

        /// <summary>
        /// Not metni: ekran adı başlık, altında "- " ile maddeler; girintili satır önceki maddenin devamıdır.
        /// </summary>
        public string Content { get; set; } = string.Empty;

        /// <summary>
        /// Panelden eklendi / düzeltildi mi; öyleyse yayın aracı notu dosyadakiyle değiştirmez.
        /// </summary>
        public bool IsEditedInPanel { get; set; }

        /// <summary>
        /// Panelden silindi mi. Kayıt tutulur ki dosyası duran not bir sonraki yayında yeniden eklenmesin; listede
        /// görünmez.
        /// </summary>
        public bool IsDeleted { get; set; }
    }
}
