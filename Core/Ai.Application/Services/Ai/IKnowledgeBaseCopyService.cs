using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ai.Domain.Entities;

namespace Ai.Application.Services
{
    /// <summary>
    /// Yeni bilginin başka uygulamaların Bilgi Bankası'na da eklenmesi (ekleme penceresindeki "Diğer uygulamalara da ekle").
    /// Her uygulamaya ayrı kayıt açılır, sonra ayrı düzenlenir. Kopyalar kaydedilmez, ana kaydın deposuna eklenir: çağıran
    /// ana kayıtla aynı SaveChanges'te yazar (biri geçersizse hiçbiri yazılmaz) ve ardından önbelleği geçersiz kılar.
    /// </summary>
    public interface IKnowledgeBaseCopyService
    {
        /// <summary>
        /// Kaynağın kopyalarını <paramref name="appCodes"/>'taki uygulamalara ekler (kaynağın uygulaması ve tekrarlar çıkarılır);
        /// liste boşsa hiçbir şey yapmaz. Yalnız şirkete özel, eklentiye ya da ürüne bağlı olmayan bilgi kopyalanır; kullanıcı
        /// uygulamanın Bilgi Bankası'nı açabilmeli, metin uygulamanın sınırına sığmalıdır. Kopyalanan uygulamaları döner.
        /// </summary>
        Task<IReadOnlyList<string>> AddCopiesAsync(
            Guid userId,
            KnowledgeBaseEntry source,
            KnowledgeBaseType sourceType,
            IReadOnlyCollection<string>? appCodes,
            CancellationToken cancellationToken = default);
    }
}
