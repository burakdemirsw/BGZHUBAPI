using System;
using Domain.Entities.Common;

namespace Extension.Domain.Entities;

/// <summary>
/// AI Sohbet'te bir eklentiyle yapılabilen iş: sohbet ekranındaki "Neler yapabilirim?" panelinde müşterinin diliyle
/// gösterilir, örnek soru tıklanınca mesaj alanına yazılır. Bütün şirketlerde ortaktır (eklentinin AI araçlarına bağlıdır).
/// AI'a verilmez; AI'ın araçları kodda (MarketplaceToolRouter, NebimToolCatalog) tanımlıdır.
/// </summary>
public class ExtensionChatFeature : BaseEntity
{
    public Guid ExtensionId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ExamplePrompt { get; set; } = string.Empty;

    /// <summary>Kaydı değiştiren iş (stok, fiyat, cevap, iade onayı…); ekranda "onayınla değişiklik yapar" yazar.</summary>
    public bool IsAction { get; set; }

    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;

    public virtual ExtensionDefinition Extension { get; set; } = null!;
}
