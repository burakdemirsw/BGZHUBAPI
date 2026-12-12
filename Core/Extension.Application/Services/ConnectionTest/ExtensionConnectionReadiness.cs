namespace Extension.Application.Services.ConnectionTest;

/// <summary>Şirket eklentisinin kullanıma hazır olup olmadığı kuralı; API yanıtı ve veri çekme kontrolü aynı kuralı kullanır.</summary>
public static class ExtensionConnectionReadiness
{
    /// <summary>
    /// Testi olmayan eklenti hep hazırdır. Testi olan eklenti son testi geçtiyse hazırdır; son test başarısızsa değildir;
    /// hiç test edilmediyse yalnız test gelmeden önce kullanımda olan (eski) bağlantı hazır sayılır.
    /// </summary>
    public static bool IsReady(string? extensionCode, bool? isConnectionTestPassed, bool isLegacyConnection) =>
        !ExtensionConnectionTestCodes.IsTestable(extensionCode) || (isConnectionTestPassed ?? isLegacyConnection);
}
