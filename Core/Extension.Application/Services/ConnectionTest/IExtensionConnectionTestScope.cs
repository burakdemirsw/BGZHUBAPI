using System;

namespace Extension.Application.Services.ConnectionTest;

/// <summary>
/// Bağlantı testi sürerken "kullanıma hazır mı" kontrolünü atlatır: test, henüz testi geçmemiş bağlantıyı denemek
/// zorundadır. Kapsam yalnız <see cref="Begin"/>'i çağıran akışta (async zincirinde) geçerlidir.
/// </summary>
public interface IExtensionConnectionTestScope
{
    /// <summary>Şu anki akış bir bağlantı testinin içinde mi.</summary>
    bool IsActive { get; }

    /// <summary>Test kapsamını açar; dönen nesne dispose edilince kapanır.</summary>
    IDisposable Begin();
}
