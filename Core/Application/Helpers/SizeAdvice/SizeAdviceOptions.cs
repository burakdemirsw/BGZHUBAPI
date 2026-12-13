namespace Application.Helpers.SizeAdvice;

/// <summary>Beden önerisinin bütün uygulamalarda ortak ayarı; appsettings → "SizeAdvice" (verilmeyen değer varsayılanda kalır).</summary>
public sealed class SizeAdviceOptions
{
    public const string SectionName = "SizeAdvice";

    /// <summary>
    /// Ürünün bir bedeni ile sonraki bedeni arasındaki çevre farkı (cm). Açıklamada yalnız tek bedenin ölçüsü yazdığı için
    /// diğer bedenler bununla hesaplanır.
    /// </summary>
    public double SizeStepCm { get; set; } = 2;
}
