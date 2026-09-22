using System;

namespace Application.Services;

/// <summary>
/// companyId ve kategori bilgisinden klasör yolu oluşturur.
/// </summary>
public static class FileUploadPathBuilder
{
    /// <summary>
    /// Klasör yolu oluşturur: companies/{companyId}/{category}/{subFolderId}
    /// </summary>
    public static string BuildFolderPath(Guid companyId, FileUploadCategory category, Guid? subFolderId = null)
    {
        var categoryFolder = category switch
        {
            FileUploadCategory.Conversation => "conversations",
            FileUploadCategory.Profile => "profiles",
            FileUploadCategory.Document => "documents",
            _ => "general"
        };

        return subFolderId.HasValue
            ? $"companies/{companyId}/{categoryFolder}/{subFolderId.Value}"
            : $"companies/{companyId}/{categoryFolder}";
    }
}
