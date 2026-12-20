using System.Net;
using Domain.Exceptions;

namespace Wms.Domain.Exceptions
{
    /// <summary>Tanım adları (XxxDesc tabloları, dillere göre) hataları.</summary>
    public static partial class WmsErrors
    {
        public static AppException DescriptionRequired(string language) =>
            new("WMS_DESC_001", $"{language} ad zorunludur.", (int)HttpStatusCode.BadRequest);

        public static AppException DescriptionLanguageInvalid(string langCode) =>
            new("WMS_DESC_002", $"'{langCode}' dili tanımlı değil ya da kapalı.", (int)HttpStatusCode.BadRequest);

        public static AppException DescriptionLanguageRepeated(string language) =>
            new("WMS_DESC_003", $"{language} ad iki kez yazılmış.", (int)HttpStatusCode.BadRequest);

        public static AppException DescriptionTooLong(string language, int maxLength) =>
            new("WMS_DESC_004", $"{language} ad en çok {maxLength} karakter olabilir.", (int)HttpStatusCode.BadRequest);

        public static AppException DefinitionCodeLocked =>
            new("WMS_DESC_005", "Kayıtlı tanımın kodu değiştirilemez; başka kod için yeni kayıt açın.", (int)HttpStatusCode.Conflict);
    }
}
