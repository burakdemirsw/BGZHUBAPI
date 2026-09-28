namespace Extension.Domain.Entities
{
    /// <summary>
    /// Kargo log işlem türü kod tablosu (CREATE, CANCEL). CargoLogs.OperationCode buraya FK verir.
    /// </summary>
    public class CargoLogOperation
    {
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
    }
}
