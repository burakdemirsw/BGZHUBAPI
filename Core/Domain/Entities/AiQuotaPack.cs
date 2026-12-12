using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>Aylık AI cevap hakkı bitince alınan ek paket (dbo.AiQuotaPacks).</summary>
    public class AiQuotaPack : BaseEntity
    {
        public string Name { get; set; } = string.Empty;
        public int AnswerCount { get; set; }
        public decimal Price { get; set; }
        public string CurrencyCode { get; set; } = "USD";
        public int SortOrder { get; set; }
        public bool IsActive { get; set; }
    }
}
