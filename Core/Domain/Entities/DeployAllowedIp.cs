#nullable enable

using Domain.Entities.Common;

namespace Domain.Entities
{
    /// <summary>
    /// Terminalden yayın uçlarına (DeployController) istek atabilecek IP (dbo.DeployAllowedIps).
    /// </summary>
    public class DeployAllowedIp : BaseEntity
    {
        public string IpAddress { get; set; } = string.Empty;
        public string? Description { get; set; }
        public bool IsActive { get; set; }
    }
}
