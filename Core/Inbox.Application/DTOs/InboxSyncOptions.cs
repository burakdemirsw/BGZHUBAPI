namespace Inbox.Application.DTOs;

/// <summary>Mesaj Merkezi eşitleme işinin ayarları (appsettings "InboxSync"; sonra Arka Plan Servisleri ekranından).</summary>
public sealed class InboxSyncOptions
{
    public const string SectionName = "InboxSync";

    public bool Enabled { get; set; } = true;
    public int PollSeconds { get; set; } = 60;
    /// <summary>Bir turda kaynak başına işlenecek en fazla kayıt.</summary>
    public int BatchSize { get; set; } = 1000;
}
