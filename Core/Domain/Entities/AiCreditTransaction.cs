using System;

namespace Domain.Entities
{
    /// <summary>
    /// Şirkete eklenen / düzeltilen AI kredisi (dbo.AiCreditTransactions). Harcama AiRequestLogs'tadır; ödemeli yüklemede
    /// tutar, kâr payı ve kur ödeme kaydındadır.
    /// </summary>
    public class AiCreditTransaction
    {
        public Guid Id { get; set; }
        public Guid CompanyId { get; set; }

        /// <summary>AiCreditTransactionTypes: LOAD (ödemeli yükleme) | MANUAL (ücretsiz ekleme / düzeltme)</summary>
        public string TypeCode { get; set; } = string.Empty;
        public decimal CreditUsd { get; set; }
        public Guid? PaymentId { get; set; }
        public string? Note { get; set; }
        public Guid? UserId { get; set; }
        public DateTime CreatedDate { get; set; }
    }
}
