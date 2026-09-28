namespace Extension.Persistance.Concretes.Services.Cargo;

/// <summary>
/// Kargo oluşturma/iptal sırasında firmaya giden/gelen gövdeyi toplar; hata olsa bile CargoLogs'a bu değerler yazılır.
/// </summary>
public sealed class CargoOperationAttempt
{
    /// <summary>Firmaya giden gövde (kimlik bilgileri hariç). Başlangıçta ortak istek JSON'udur.</summary>
    public string? RequestJson { get; set; }

    /// <summary>Firmadan dönen ham cevap.</summary>
    public string? ResponseJson { get; set; }
}
