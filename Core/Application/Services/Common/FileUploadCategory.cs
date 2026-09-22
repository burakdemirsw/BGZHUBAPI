namespace Application.Services;

/// <summary>
/// Dosya yükleme kategorileri. Klasör yapısını belirler.
/// Yol formatı: companies/{companyId}/{category}/{subFolderId}
/// </summary>
public enum FileUploadCategory
{
    /// <summary>Genel dosyalar: companies/{companyId}/general</summary>
    General,

    /// <summary>Konuşma dosyaları: companies/{companyId}/conversations/{conversationId}</summary>
    Conversation,

    /// <summary>Profil fotoğrafları: companies/{companyId}/profiles/{userId}</summary>
    Profile,

    /// <summary>Dokümanlar: companies/{companyId}/documents/{subFolderId}</summary>
    Document
}
