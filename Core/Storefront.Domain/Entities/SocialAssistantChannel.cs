using System;
using Domain.Entities.Common;

namespace Storefront.Domain.Entities;

/// <summary>
/// dbo.SocialAssistantChannels — bağlı sosyal medya hesabında (Instagram bağlantısı, eklenti kaydı) asistanın cevap yazıp
/// yazmadığı. Kayıt yoksa AI kapalıdır. Asistan yalnız açıldığı andan sonra gelen mesajlara cevap yazar.
/// </summary>
public class SocialAssistantChannel : BaseEntity
{
    public Guid CompanyId { get; set; }
    /// <summary>Hesabın bağlantısı (dbo.CompanyExtensions.Id).</summary>
    public Guid CompanyExtensionId { get; set; }
    /// <summary>Kanal (<see cref="Constants.SocialAssistantCodes.Channels"/>).</summary>
    public string ChannelCode { get; set; } = string.Empty;
    public bool IsAiEnabled { get; set; }
    /// <summary>AI'ın son açıldığı an (UTC); bundan önceki mesajlara cevap yazılmaz.</summary>
    public DateTime? AiEnabledDate { get; set; }
    public Guid? LastUpdatedUserId { get; set; }
}
