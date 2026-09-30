namespace Api.OpenApi;

/// <summary>
/// OpenAPI dokümanına yazılacak dışa açık sunucu adresleri (appsettings → OpenApi).
/// Liste boşsa ASP.NET'in kendi tespit ettiği adres kullanılır.
/// </summary>
public sealed class OpenApiServerSettings
{
    /// <summary>
    /// Dışarıdan erişilebilir API kök adresleri. İlk kayıt Scalar'da varsayılan olarak seçilir.
    /// </summary>
    public List<string> BaseUrls { get; set; } = [];
}
