namespace Domain.Enums;

/// <summary>
/// AiMessage kaydının rolünü/kaynağını belirler.
/// Değerler DB'de string olarak saklanır, ToString() ile doğrudan kullanılır.
/// </summary>
public enum AiMessageSource
{
    /// <summary>
    /// Kullanıcıdan gelen mesaj.
    /// </summary>
    user,

    /// <summary>
    /// AI asistandan gelen yanıt.
    /// </summary>
    assistant,

    /// <summary>
    /// AI'ın çağırdığı tool/function isteği.
    /// </summary>
    function_call,

    /// <summary>
    /// Tool/function çağrısının sonucu.
    /// </summary>
    function_call_output
}