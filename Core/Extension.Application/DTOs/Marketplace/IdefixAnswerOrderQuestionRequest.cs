namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// İdefix sipariş sorusunu yanıtlama isteği (POST pim/vendor/{vendorId}/order-question/{questionId}/answer).
/// </summary>
/// <param name="QuestionId">Yanıtlanacak sipariş sorusunun id değeri.</param>
/// <param name="Answer">Müşteriye iletilecek yanıt metni.</param>
/// <param name="Type">İdefix yanıt tipi; dokümanda yalnızca 1 örneklenir.</param>
public sealed record IdefixAnswerOrderQuestionRequest(
    long? QuestionId = null,
    string? Answer = null,
    int Type = 1);
