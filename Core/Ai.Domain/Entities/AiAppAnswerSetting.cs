using System;
using Domain.Entities;
using Domain.Entities.Common;

namespace Ai.Domain.Entities
{
    /// <summary>
    /// AI uygulamasının cevap kuralları (internette arama ve soru başına sınırlar): uygulama + şirket başına tek satır.
    /// CompanyId boşsa uygulamanın bütün şirketler için geçerli ayarıdır; arama orada kapalıysa hiçbir şirkette çalışmaz.
    /// Şirketin satırında boş sınır, genel ayarın değeridir.
    /// </summary>
    public class AiAppAnswerSetting : BaseEntity
    {
        /// <summary>Uygulama kodu (dbo.Applications.Code; AiAnswerApps).</summary>
        public string AppCode { get; set; } = string.Empty;

        /// <summary>Boşsa genel ayar (bütün şirketler).</summary>
        public Guid? CompanyId { get; set; }

        public bool IsWebSearchEnabled { get; set; }

        /// <summary>En yüksek düşünme düzeyinde bir soruda en fazla arama; düşük düzeyler bunun bir kısmını kullanır (AiAnswerEfforts).</summary>
        public int? MaxWebSearches { get; set; }

        /// <summary>En yüksek düşünme düzeyinde bir soruda en fazla açılıp okunan sayfa.</summary>
        public int? MaxWebPages { get; set; }

        /// <summary>Kullanıcı seçmediyse geçerli düşünme düzeyi (AiAnswerEfforts); genel ayarda da boşsa modelin kendi seviyesi.</summary>
        public string? DefaultEffort { get; set; }

        /// <summary>Kullanıcının seçebileceği en yüksek düşünme düzeyi; genel ayarda da boşsa sınır yoktur.</summary>
        public string? MaxEffort { get; set; }

        /// <summary>Bir sorunun harcayabileceği en fazla kredi; genel ayarda da boşsa sınır yoktur.</summary>
        public decimal? MaxCreditsPerQuestion { get; set; }

        /// <summary>Model cevaplamadan önce düşünür; şirkette boşsa genel ayarın değeri, genelde de boşsa açık.</summary>
        public bool? IsThinkingEnabled { get; set; }

        public virtual Company? Company { get; set; }
    }
}
