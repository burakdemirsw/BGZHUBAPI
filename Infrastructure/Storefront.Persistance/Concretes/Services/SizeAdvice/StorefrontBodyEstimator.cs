namespace Storefront.Persistance.Concretes.Services.SizeAdvice;

/// <summary>
/// Boy ve kilodan göğüs ve basen çevresi tahmini. Katsayılar herkese açık ANSUR II vücut ölçüsü araştırmasından (1.986 kadın,
/// 4.082 erkek) doğrusal regresyonla çıkarıldı; ortalama hata kadında göğüs 3,4 / basen 2,3 cm, erkekte 2,6 / 2,1 cm'dir,
/// yani yaklaşık bir beden. Bel tahmin edilmez: hata daha büyüktür ve araştırmada bel göbek hizasından ölçülmüştür.
/// </summary>
internal static class StorefrontBodyEstimator
{
    private const double MinReliableBmi = 18;
    private const double MaxReliableBmi = 35;

    public static (double Chest, double Hip) Estimate(double heightCm, double weightKg, bool isMale)
        => isMale
            ? (103.6434 - (0.2909 * heightCm) + (0.6235 * weightKg), 80.8411 - (0.1401 * heightCm) + (0.5346 * weightKg))
            : (99.0341 - (0.3292 * heightCm) + (0.7269 * weightKg), 84.6892 - (0.1784 * heightCm) + (0.6861 * weightKg));

    /// <summary>Araştırmada az kişinin bulunduğu boy / kilo oranlarında tahmin güvenilir değildir.</summary>
    public static bool IsReliable(double heightCm, double weightKg)
        => weightKg / (heightCm / 100 * (heightCm / 100)) is >= MinReliableBmi and <= MaxReliableBmi;
}
