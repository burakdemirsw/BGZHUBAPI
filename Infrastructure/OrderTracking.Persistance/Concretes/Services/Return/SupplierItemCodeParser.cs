namespace OrderTracking.Persistance.Concretes.Services.Return
{
    /// <summary>
    /// Sitenin tedarikçi kodunu ürün / renk / beden koduna ayırır. Ticimax gibi siteler stok kodunu
    /// birleşik gönderir: <c>NEBIMV3|EH-6023|017|M</c> → ürün <c>EH-6023</c>, renk <c>017</c>, beden <c>M</c>.
    /// Ayraç yoksa değerin tamamı ürün kodudur.
    /// </summary>
    internal static class SupplierItemCodeParser
    {
        private const char Separator = '|';

        /// <summary>
        /// Birleşik kodu parçalar. Dört parçada ilk parça kaynak adıdır (NEBIMV3) ve atılır;
        /// üç parçada sırayla ürün/renk/beden, iki parçada ürün/renk okunur.
        /// </summary>
        internal static (string? ItemCode, string? ColorCode, string? ItemDim1Code) Parse(string? supplierCode)
        {
            if (string.IsNullOrWhiteSpace(supplierCode))
                return (null, null, null);

            var parts = supplierCode.Split(Separator);
            if (parts.Length == 1)
                return (Clean(parts[0]), null, null);

            // Dörtten uzun kodlarda da son üç parça ürün/renk/beden olarak okunur.
            var offset = parts.Length >= 4 ? parts.Length - 3 : 0;

            return (
                Clean(parts[offset]),
                parts.Length > offset + 1 ? Clean(parts[offset + 1]) : null,
                parts.Length > offset + 2 ? Clean(parts[offset + 2]) : null);
        }

        private static string? Clean(string? value)
        {
            var trimmed = value?.Trim();
            return string.IsNullOrEmpty(trimmed) ? null : trimmed;
        }
    }
}
