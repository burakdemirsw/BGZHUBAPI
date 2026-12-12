using System;
using System.Threading;
using Extension.Application.Services.ConnectionTest;

namespace Extension.Persistance.Concretes.Services.ConnectionTest;

/// <summary>
/// Test kapsamını <see cref="AsyncLocal{T}"/> ile tutar: yalnız testi başlatan isteğin async zinciri görür, aynı anda
/// çalışan diğer istekler ve arka plan işleri etkilenmez. Durum taşımadığı için singleton kaydedilir.
/// </summary>
public sealed class ExtensionConnectionTestScope : IExtensionConnectionTestScope
{
    private static readonly AsyncLocal<bool> Active = new();

    /// <inheritdoc />
    public bool IsActive => Active.Value;

    /// <inheritdoc />
    public IDisposable Begin()
    {
        var previous = Active.Value;
        Active.Value = true;
        return new Closer(previous);
    }

    private sealed class Closer(bool previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            Active.Value = previous;
        }
    }
}
