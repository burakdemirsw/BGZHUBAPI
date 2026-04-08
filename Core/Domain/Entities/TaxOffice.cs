using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Vergi dairesi tanımı
    /// </summary>
    public class TaxOffice : BaseEntity
    {
        public string TaxOfficeDescription { get; set; }
        public bool IsBlocked { get; set; }
    }
}
