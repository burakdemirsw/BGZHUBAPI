namespace Application.Constants;

/// <summary>
/// Integration related enums and helpers to centralize magic strings (connection type codes and property keys).
/// Use the extension methods to get the underlying string value stored in DB.
/// </summary>
public static class IntegrationConstants
{
    public enum IntegrationConnectionTypeCode
    {
        XML_URL
    }

    public enum IntegrationPropertyKey
    {
        WebServisKodu,
        AlanAdi,
        KargoFirmaId,
        XmlUrl,

        // Trendyol
        TrendyolSupplierId,
        TrendyolApiKey,
        TrendyolApiSecret
    }

}

public static class IntegrationEnumExtensions
{
    public static string ToCode(this IntegrationConstants.IntegrationConnectionTypeCode code) => code switch
    {
        IntegrationConstants.IntegrationConnectionTypeCode.XML_URL => "Ticimax XML Feed",
        _ => string.Empty
    };

    public static string ToKey(this IntegrationConstants.IntegrationPropertyKey key) => key switch
    {
        IntegrationConstants.IntegrationPropertyKey.WebServisKodu => "Web_Servis_Kodu",
        IntegrationConstants.IntegrationPropertyKey.AlanAdi => "Alan_Adı",
        IntegrationConstants.IntegrationPropertyKey.KargoFirmaId => "Kargo_Firma_Id",
        IntegrationConstants.IntegrationPropertyKey.XmlUrl => "Xml_Url",
        IntegrationConstants.IntegrationPropertyKey.TrendyolSupplierId => "Trendyol_Supplier_Id",
        IntegrationConstants.IntegrationPropertyKey.TrendyolApiKey => "Trendyol_Api_Key",
        IntegrationConstants.IntegrationPropertyKey.TrendyolApiSecret => "Trendyol_Api_Secret",
        _ => string.Empty
    };
}
