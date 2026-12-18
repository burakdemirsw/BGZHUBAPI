#nullable enable

using System.Collections.Generic;
using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Bildirim tipi (ör. Soru &amp; Cevap'ta "Yeni soru"). Tipler uygulamaların kodunda tanımlıdır ve API açılırken bu
    /// tabloya yazılır; yalnız <see cref="IsActive"/> veritabanında değiştirilir (tipi bütün şirketlerde kapatır).
    /// Şirketin seçimi <see cref="CompanyPushNotificationSetting"/>'tedir; seçimi yoksa <see cref="IsDefaultEnabled"/> geçer.
    /// </summary>
    public class PushNotificationType : BaseEntity
    {
        /// <summary>Tipin sabit kodu (ör. MQ_NEW_QUESTION).</summary>
        public string Code { get; set; } = string.Empty;

        /// <summary>Tipin uygulaması: Uygulama Tanımları'ndaki uygulama kodu (ör. MARKETPLACE_QUESTIONS).</summary>
        public string AppCode { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }

        /// <summary>Alıcının rolünde olması gereken menü (ör. /marketplace-questions).</summary>
        public string MenuUrl { get; set; } = string.Empty;

        public bool IsDefaultEnabled { get; set; }

        /// <summary>Bildirim mail olarak da alınabilir; şirket açmadan mail gitmez.</summary>
        public bool SupportsEmail { get; set; }

        /// <summary>Bildirim SMS olarak da alınabilir; şirket açmadan ve uygulamanın SMS terminalini seçmeden SMS gitmez.</summary>
        public bool SupportsSms { get; set; }
        public bool IsActive { get; set; } = true;
        public int SortOrder { get; set; }

        /// <summary>Tipin şirkette değiştirilebilen tek ayarı (ör. "Kaç saat önce"); yoksa boş.</summary>
        public string? ParameterLabel { get; set; }
        public string? ParameterDescription { get; set; }

        /// <summary>int ya da bool (bool 0 / 1 olarak tutulur).</summary>
        public string? ParameterDataType { get; set; }
        public int? ParameterDefaultValue { get; set; }
        public int? ParameterMinValue { get; set; }
        public int? ParameterMaxValue { get; set; }

        public virtual ICollection<CompanyPushNotificationSetting> CompanySettings { get; set; } = [];
    }
}
