using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Lisans ve kredi ödemesinin havaleyle alındığı banka hesabı (dbo.SubscriptionBankAccounts; Lisanslar &gt; Havale / EFT).
    /// Aktif hesap varsa müşteri sepetini havaleyle ödeyebilir; ödeme Sistem Yöneticisi onaylayınca tanımlanır.
    /// </summary>
    public class SubscriptionBankAccount : BaseEntity
    {
        public string BankName { get; set; } = string.Empty;

        /// <summary>Hesap sahibinin (alıcının) unvanı.</summary>
        public string AccountName { get; set; } = string.Empty;

        /// <summary>Boşluksuz, büyük harfle.</summary>
        public string Iban { get; set; } = string.Empty;

        public int OrderIndex { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
