using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Extension.Domain.Entities
{
    /// <summary>
    /// Kargo oluşturma/iptal denemelerinin iş seviyesindeki kaydı (başarılı ve hatalı).
    /// ExtensionRequestLogs ham HTTP çağrısını tutar; bu tablo hangi gönderinin hangi firmada neden
    /// oluşturulamadığını/iptal edilemediğini tek satırda gösterir.
    /// </summary>
    public class CargoLog : BaseEntity
    {
        public Guid CompanyId { get; set; }

        /// <summary>dbo.ExtensionDefinitions (Id) — kargo firması (mngcargo, arascargo ...).</summary>
        public Guid ExtensionId { get; set; }

        /// <summary>dbo.CargoLogOperations (Code) — CREATE, CANCEL.</summary>
        public string OperationCode { get; set; } = string.Empty;

        /// <summary>Sipariş / irsaliye numarası (iptalde gönderilmemişse boş).</summary>
        public string? OrderNumber { get; set; }

        /// <summary>Kargo firmasına gönderilen entegrasyon (referans) kodu.</summary>
        public string? ReferenceId { get; set; }

        public bool IsSuccess { get; set; }

        /// <summary>Başarılı oluşturmada firmanın verdiği takip numarası.</summary>
        public string? TrackingNumber { get; set; }

        /// <summary>Hata kodu (AppException.ErrorCode veya exception tipi).</summary>
        public string? ErrorCode { get; set; }

        public string? ErrorMessage { get; set; }

        /// <summary>Firmaya gönderilen gövde (kimlik bilgileri hariç).</summary>
        public string? RequestJson { get; set; }

        /// <summary>Firmadan dönen ham cevap.</summary>
        public string? ResponseJson { get; set; }

        public long DurationMs { get; set; }

        // Navigation properties
        public virtual Company Company { get; set; } = null!;
        public virtual ExtensionDefinition Extension { get; set; } = null!;
        public virtual CargoLogOperation Operation { get; set; } = null!;
    }
}
