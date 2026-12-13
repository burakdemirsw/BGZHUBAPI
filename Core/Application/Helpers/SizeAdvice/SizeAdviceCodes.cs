namespace Application.Helpers.SizeAdvice;

/// <summary>Beden önerisinin sonucu.</summary>
public static class SizeAdviceStatuses
{
    public const string Recommended = "recommended";
    /// <summary>Üründe müşteriye uygun beden yok.</summary>
    public const string NoSize = "no_size";
    /// <summary>Boy / kilo, ölçü ya da cinsiyet bilinmiyor.</summary>
    public const string NeedsInput = "needs_input";
    /// <summary>Bu ürüne (ayakkabı, aksesuar, çocuk ürünü, tanınmayan beden) öneri yapılmaz.</summary>
    public const string Unsupported = "unsupported";
}

/// <summary>Beden önerisinin güven düzeyi.</summary>
public static class SizeConfidences
{
    public const string High = "high";
    public const string Medium = "medium";
    public const string Low = "low";
}

/// <summary>Müşterinin istediği duruş: dar, normal, bol.</summary>
public static class SizePreferences
{
    public const string Slim = "slim";
    public const string Regular = "regular";
    public const string Loose = "loose";
    public static readonly string[] All = [Slim, Regular, Loose];
}

/// <summary>Beden tablosunun cinsiyeti.</summary>
public static class SizeGenders
{
    public const string Female = "female";
    public const string Male = "male";
}
