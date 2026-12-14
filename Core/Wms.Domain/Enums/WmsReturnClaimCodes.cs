namespace Wms.Domain.Enums
{
    /// <summary>dbo.WmsReturnClaimStatus: iade talebinin kodda karşılığı olan durumları.</summary>
    public static class WmsReturnClaimStatusCodes
    {
        public const byte Accepted = 4;
        public const byte Rejected = 5;
        public const byte Cancelled = 9;
    }

    /// <summary>dbo.WmsAfterReturnClaimActions: müşterinin istediği işlemin kodda karşılığı olanları.</summary>
    public static class WmsReturnClaimActionCodes
    {
        /// <summary>Tutar müşterinin banka hesabına (IBAN) aktarılır.</summary>
        public const string Bank = "BANK";

        /// <summary>Müşteri yerine başka beden / renk ister.</summary>
        public const string Exchange = "EXCHANGE";

        /// <summary>Tutar hediye çeki olarak verilir.</summary>
        public const string GiftVoucher = "GIFTCARD";
    }
}
