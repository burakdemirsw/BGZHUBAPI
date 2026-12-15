#nullable enable

using System;
using System.Collections.Generic;
using System.Threading;
using Ai.Application.DTOs.Chat;

namespace Ai.Application.Services;

/// <summary>Şu an hazırlanan cevaplar: adımları izlenir, soran durdurabilir. Konuşma başına aynı anda tek cevap hazırlanır.</summary>
public interface IAiChatRunTracker
{
    /// <summary>Cevabın hazırlanmaya başladığını bildirir; dönen kayıt bırakılınca (Dispose) izleme biter.</summary>
    /// <param name="userId">Soruyu soran; yalnız o durdurabilir.</param>
    /// <param name="onStep">Adım başlayınca, değişince ve bitince çağrılır.</param>
    /// <param name="cancellationToken">Uygulamanın kapanışı gibi dış iptal; <see cref="IAiChatRun.Token"/> buna da bağlıdır.</param>
    IAiChatRun Begin(Guid conversationId, Guid? userId, Action<AiChatStep> onStep, CancellationToken cancellationToken);

    /// <summary>Konuşmada hazırlanan cevabın durumu; hazırlanmıyorsa null.</summary>
    /// <param name="userId">Durumu isteyen kullanıcı.</param>
    AiChatProgress? Find(Guid conversationId, Guid userId);

    /// <summary>Cevabı durdurur. Hazırlanan cevap yoksa ya da soruyu başkası sorduysa false.</summary>
    bool TryStop(Guid conversationId, Guid userId);
}

/// <summary>Hazırlanan tek cevap. Adım sayısı sınırlıdır; sınırdan sonraki adımlar yazılmaz.</summary>
public interface IAiChatRun : IDisposable
{
    /// <summary>Kullanıcı durdurunca ya da uygulama kapanınca iptal olur. Kayıt değiştiren işe verilmez, o yarıda kesilmez.</summary>
    CancellationToken Token { get; }

    bool IsStopRequested { get; }

    long ElapsedMs { get; }

    /// <summary>Adımı başlatır.</summary>
    /// <param name="id">Adımın kimliği verilecekse; boşsa üretilir. Aynı kimlikle süren adım varsa onun bilgileri yenilenir.</param>
    /// <returns>Adımın kimliği.</returns>
    string Start(string kind, string title, string? detail, string? id = null);

    /// <summary>Süren adımı bitirir; bilinmeyen ya da bitmiş adımda bir şey yapmaz.</summary>
    /// <param name="detail">Doluysa adımın açıklaması bununla değişir.</param>
    void Finish(string id, bool isSuccess, string? result = null, string? detail = null);

    /// <summary>Modelin yazdığı ara cümle.</summary>
    void AddNote(string text);

    /// <summary>Süren adımları kapatır ve bütün adımları döner.</summary>
    List<AiChatStep> Close();
}
