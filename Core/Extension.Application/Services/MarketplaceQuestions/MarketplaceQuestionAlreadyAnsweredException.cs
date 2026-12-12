using System;

namespace Extension.Application.Services.MarketplaceQuestions;

/// <summary>
/// Pazaryeri soruyu daha önce cevaplanmış saydığı için cevabı reddetti (ör. soru pazaryerinin kendi panelinden
/// cevaplandı, bizdeki kayıt henüz senkronlanmadı). Cevap gönderilmez; soru pazaryerinden yeniden okunmalıdır.
/// </summary>
public sealed class MarketplaceQuestionAlreadyAnsweredException(string message, Exception? innerException = null)
    : InvalidOperationException(message, innerException);
