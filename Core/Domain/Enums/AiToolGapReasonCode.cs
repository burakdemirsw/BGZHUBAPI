namespace Domain.Enums;

/// <summary>
/// Tool'ların yetersiz kaldığı durum türleri. Değerler AiToolGapReasons.Code ile birebir eşleşir
/// (ToString() ile kullanılır); hangi türün kaydedileceği AiToolGapReasons.IsActive ile yönetilir.
/// </summary>
public enum AiToolGapReasonCode
{
    /// <summary>
    /// Nebim: veri talebi hiçbir sorgu kategorisiyle eşleşmedi.
    /// </summary>
    NoMatchingCategory,

    /// <summary>
    /// Nebim: kategori eşleşti ama kategoride uygun tool yok.
    /// </summary>
    NoMatchingToolInMatchedCategories,

    /// <summary>
    /// Seçilen extension için hiç tool tanımlı değil.
    /// </summary>
    ExtensionHasNoTools,

    /// <summary>
    /// Model tool çağırdı ama tool hata döndü.
    /// </summary>
    ToolExecutionFailed,

    /// <summary>
    /// Tool başarılı çalıştı ama kayıt döndürmedi.
    /// </summary>
    ToolReturnedNoData,

    /// <summary>
    /// Model → tool döngüsü tur limitini aştı.
    /// </summary>
    ToolRoundLimitReached
}
