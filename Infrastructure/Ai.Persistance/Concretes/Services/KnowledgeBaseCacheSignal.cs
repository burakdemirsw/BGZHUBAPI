using System.Threading;
using Ai.Application.Services;

namespace Ai.Persistance.Concretes.Services
{
    /// <inheritdoc cref="IKnowledgeBaseCacheSignal" />
    public sealed class KnowledgeBaseCacheSignal : IKnowledgeBaseCacheSignal
    {
        private long _version;

        /// <inheritdoc />
        public long Version => Interlocked.Read(ref _version);

        /// <inheritdoc />
        public void Changed() => Interlocked.Increment(ref _version);
    }
}
