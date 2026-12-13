using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;

namespace Persistance.Concretes.Services
{
    /// <summary>Şifre sıfırlama kodu isteyen adresler; maili <see cref="PasswordResetSender"/> gönderir.</summary>
    public sealed class PasswordResetQueue
    {
        private const int Capacity = 200;

        // Dolarsa yeni istek düşer: bekleyenlerin maili, art arda istek yağdıran yüzünden kaybolmaz
        private readonly Channel<string> _channel = Channel.CreateBounded<string>(
            new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

        public void Enqueue(string email) => _channel.Writer.TryWrite(email);

        public IAsyncEnumerable<string> ReadAllAsync(CancellationToken cancellationToken) =>
            _channel.Reader.ReadAllAsync(cancellationToken);
    }
}
