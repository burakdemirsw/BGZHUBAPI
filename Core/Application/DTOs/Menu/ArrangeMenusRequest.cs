using System;
using System.Collections.Generic;

namespace Application.DTOs.Menu;

/// <summary>
/// Yan menünün düzenleme modundan gelen değişiklikler: yalnız değişen menüler gönderilir, tek seferde kaydedilir.
/// </summary>
public record ArrangeMenusRequest(List<ArrangeMenuItem> Items);

/// <summary>
/// Bir menünün yan menüde değiştirilebilen alanları: ad, kardeşleri arasındaki sıra ve bölüm başlığı olup olmadığı.
/// Üst menü, adres, simge gibi alanlara dokunulmaz.
/// </summary>
public record ArrangeMenuItem(Guid Id, string Name, int OrderIndex, bool IsTitle);
