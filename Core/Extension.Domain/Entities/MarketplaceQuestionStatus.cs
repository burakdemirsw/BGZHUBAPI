using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Pazaryeri sorusunun sağlayıcıdan bağımsız durumu (WAITING, ANSWERED, REJECTED, REPORTED, CLOSED).
    /// Sağlayıcının ham durumu <see cref="MarketplaceQuestionStatusMapping"/> ile bu koda çevrilir.
    /// </summary>
    public class MarketplaceQuestionStatus : BaseEntity
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;

        /// <summary>Soru hâlâ cevap bekliyor mu. Açık sorular senkronda durum değişikliği için yeniden taranır.</summary>
        public bool IsOpen { get; set; }

        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
