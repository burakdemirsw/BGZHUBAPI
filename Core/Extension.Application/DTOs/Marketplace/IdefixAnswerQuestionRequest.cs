namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// İdefix ürün sorusunu yanıtlama isteği (POST pim/vendor/{vendorId}/question/{questionId}/answer).
/// </summary>
/// <param name="QuestionId">Yanıtlanacak sorunun id değeri.</param>
/// <param name="Answer">Müşteriye yayınlanacak yanıt metni.</param>
public sealed record IdefixAnswerQuestionRequest(
    long? QuestionId = null,
    string? Answer = null);
