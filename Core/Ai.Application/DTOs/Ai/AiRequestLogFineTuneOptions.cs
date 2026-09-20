namespace Application.DTOs.Common;

/// <summary>
/// AiRequestLog tabanlı Qwen fine-tune pipeline ayarları.
/// </summary>
public sealed class AiRequestLogFineTuneOptions
{
    /// <summary>
    /// Dataset dosyalarının yazılacağı klasör yolu.
    /// </summary>
    public string DatasetOutputDirectory { get; set; } = "App_Data/ai-requestlog-finetune";

    /// <summary>
    /// Varsayılan örnek sayısı.
    /// </summary>
    public int DefaultTake { get; set; } = 800;

    /// <summary>
    /// Tek istekte izin verilen maksimum örnek sayısı.
    /// </summary>
    public int MaxTake { get; set; } = 5000;

    /// <summary>
    /// İstekte null ise trainer'ın otomatik çalıştırılıp çalıştırılmayacağı.
    /// </summary>
    public bool ExecuteTrainerByDefault { get; set; }

    /// <summary>
    /// Trainer komutu. {datasetPath} ve {companyId} placeholder'larını destekler.
    /// </summary>
    public string? TrainerCommand { get; set; }

    /// <summary>
    /// Trainer timeout süresi (saniye).
    /// </summary>
    public int TrainerTimeoutSeconds { get; set; } = 1800;

    /// <summary>
    /// Örnek başına request metni maksimum karakter limiti.
    /// </summary>
    public int MaxRequestChars { get; set; } = 10000;

    /// <summary>
    /// Örnek başına response metni maksimum karakter limiti.
    /// </summary>
    public int MaxResponseChars { get; set; } = 10000;
}
