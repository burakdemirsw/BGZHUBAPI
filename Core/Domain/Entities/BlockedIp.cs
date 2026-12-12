#nullable enable

using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// API'ye erişimi kalıcı olarak kapatılan IP (dbo.BlockedIps). Yayın uçlarına (DeployController) izin verilmeyen
    /// IP'den istek atan adres buraya yazılır; o IP'den gelen bütün istekler kesilir.
    /// </summary>
    public class BlockedIp : BaseEntity
    {
        public string IpAddress { get; set; } = string.Empty;
        public string? Reason { get; set; }

        /// <summary>
        /// Engel geçerli mi; engeli kaldırmak için false yapılır (kayıt geçmiş için kalır).
        /// </summary>
        public bool IsActive { get; set; }
    }
}
