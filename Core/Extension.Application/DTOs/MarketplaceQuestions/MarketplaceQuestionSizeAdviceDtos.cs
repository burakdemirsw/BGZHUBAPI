using System.Collections.Generic;

namespace Extension.Application.DTOs.MarketplaceQuestions;

/// <summary>
/// Müşterinin soruda yazdığı boy, kilo ve ölçülerden yapılan beden hesabı. AI bu bedeni yazar; mağaza da taslağın
/// yanında görür (müşteriye gitmez).
/// </summary>
/// <param name="CustomerText">Sorudan okunan ölçüler ("165 cm boy, 60 kg"); yanlış okunduysa fark edilsin diye gösterilir.</param>
/// <param name="Size">Önerilen beden; boşsa üründe müşteriye uygun beden yoktur.</param>
/// <param name="Confidence">high, medium veya low; low ise taslak kontrol ister.</param>
/// <param name="Summary">Sonucun kısa cümlesi.</param>
/// <param name="Reasons">Hesabın nedenleri (ürünün ölçüsü, manken, boy farkı).</param>
/// <param name="IsInStock">Önerilen beden stokta mı.</param>
/// <param name="AlternativeSize">Diğer seçenek; yoksa boş.</param>
/// <param name="AlternativeNote">Diğer seçeneğin hangi durumda uygun olduğu.</param>
public sealed record MarketplaceQuestionSizeAdvice(
    string CustomerText,
    string? Size,
    string Confidence,
    string Summary,
    IReadOnlyList<string> Reasons,
    bool IsInStock,
    string? AlternativeSize,
    string? AlternativeNote);
