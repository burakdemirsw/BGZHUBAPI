namespace Application.DTOs.Common;

/// <summary>
/// Nebim query execution log tabanlı yerel planner eğitim ayarları.
/// </summary>
public sealed class NebimPlannerTrainingOptions
{
    /// <summary>
    /// Eğitim dataset dosyalarının yazılacağı klasör yolu.
    /// Relative path verilirse ContentRoot altında oluşturulur.
    /// </summary>
    public string DatasetOutputDirectory { get; set; } = "App_Data/nebim-planner-training";

    /// <summary>
    /// İstekte belirtilmediğinde varsayılan örnek sayısı.
    /// </summary>
    public int DefaultTake { get; set; } = 500;

    /// <summary>
    /// Tek seferde izin verilen maksimum örnek sayısı.
    /// </summary>
    public int MaxTake { get; set; } = 5000;

    /// <summary>
    /// Endpoint çağrısında ExecuteTrainer null ise trainer script çalıştırılsın mı.
    /// </summary>
    public bool ExecuteTrainerByDefault { get; set; } = false;

    /// <summary>
    /// Eğitim script komutu. Örn: python scripts/train_planner.py --dataset "{datasetPath}" --company "{companyId}"
    /// </summary>
    public string? TrainerCommand { get; set; }

    /// <summary>
    /// Trainer komutu timeout süresi (saniye).
    /// </summary>
    public int TrainerTimeoutSeconds { get; set; } = 1800;

    /// <summary>
    /// Train-local akışında Nebim DB içindeki MSG_ prosedürleri de dataset'e eklensin mi.
    /// </summary>
    public bool IncludeMsgProcedures { get; set; } = true;

    /// <summary>
    /// Nebim DB'den eklenecek en fazla MSG_ prosedür sayısı.
    /// </summary>
    public int MaxMsgProcedures { get; set; } = 2000;

    /// <summary>
    /// Dataset satırına eklenecek prosedür SQL metni için maksimum karakter sayısı.
    /// </summary>
    public int MaxProcedureDefinitionLength { get; set; } = 12000;
}
