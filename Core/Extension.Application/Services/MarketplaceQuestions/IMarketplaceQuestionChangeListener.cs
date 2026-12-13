using System;
using System.Collections.Generic;

namespace Extension.Application.Services.MarketplaceQuestions;

/// <summary>
/// Sorusu eklenen, güncellenen ya da cevaplanan kayıtları öğrenmek isteyen uygulamalar (ör. Mesaj Merkezi) bu arayüzü
/// uygular. Kayıt veritabanına yazıldıktan sonra çağrılır. Uygulayan beklemeden döner ve hata fırlatmaz: senkron ve
/// cevaplama etkilenmez.
/// </summary>
public interface IMarketplaceQuestionChangeListener
{
    void OnQuestionsChanged(IReadOnlyCollection<Guid> questionIds);
}
