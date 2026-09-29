using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Kargo firmasında açılmış gönderi. Bir satır = firmada gerçekten oluşmuş bir gönderi;
    /// başarısız denemeler burada tutulmaz, ham istek/cevap ise ExtensionRequestLogs'tadır.
    /// İptal yeni satır açmaz, mevcut satırı iptal olarak işaretler.
    /// </summary>
    public class CargoShipment : BaseEntity
    {
        public Guid CompanyId { get; set; }

        /// <summary>dbo.ExtensionDefinitions (Id) — kargo firması (dhlcargo, arascargo ...).</summary>
        public Guid ExtensionId { get; set; }

        /// <summary>Sipariş / irsaliye numarası.</summary>
        public string? OrderNumber { get; set; }

        /// <summary>Firmaya gönderilen entegrasyon (referans) kodu; şirket içinde tekildir.</summary>
        public string ReferenceId { get; set; } = string.Empty;

        /// <summary>İade gönderisi mi (paket müşteriden şirkete gelir).</summary>
        public bool IsReturn { get; set; }

        /// <summary>Firmanın verdiği takip numarası (DHL iadesinde fatura numarası).</summary>
        public string? TrackingNumber { get; set; }

        /// <summary>Takip / iade etiketi adresi.</summary>
        public string? TrackingUrl { get; set; }

        /// <summary>Firmanın döndüğü ZPL etiket(ler)i; çok parçalı gönderide satır satır saklanır.</summary>
        public string? BarcodeZplCode { get; set; }

        /// <summary>1: Dosya, 2: Mi, 3: Paket, 4: Koli.</summary>
        public int PackagingType { get; set; }

        /// <summary>1: Gönderici öder, 2: Alıcı öder.</summary>
        public int PaymentType { get; set; }

        /// <summary>Kapıda ödemeli gönderi mi.</summary>
        public bool IsCashOnDelivery { get; set; }

        /// <summary>Kapıda ödeme tutarı; yalnızca kapıda ödemeli gönderide dolu.</summary>
        public decimal CodAmount { get; set; }

        public int PieceCount { get; set; }

        public int Desi { get; set; }

        public int Kg { get; set; }

        public bool IsCancelled { get; set; }

        public DateTime? CancelledDate { get; set; }

        // Navigation properties
        public virtual Company Company { get; set; } = null!;
        public virtual ExtensionDefinition Extension { get; set; } = null!;
    }
}
