namespace Extension.Application.DTOs.Marketplace;

/// <summary>
/// İdefix ürün sorusu veya sipariş sorusunu id ile getirme parametresi.
/// </summary>
/// <param name="QuestionId">Sorunun id değeri.</param>
public sealed record IdefixQuestionIdQuery(long? QuestionId = null);
