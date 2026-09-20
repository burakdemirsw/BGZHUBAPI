using System;

namespace Wms.Domain.Entities.ReadOnly
{
    /// <summary>
    /// Ana sistemin dbo.ExtensionDefinitions tablosunun WMS tarafındaki salt okunur görünümü.
    /// WmsOrders.ExtensionCode bu tabloya FK verir; aktarımda kodun tanımlı olduğu buradan doğrulanır.
    /// Yazma yalnızca ana sistemden yapılır.
    /// </summary>
    public class ExtensionRef
    {
        public Guid Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool IsActive { get; set; }
    }
}
