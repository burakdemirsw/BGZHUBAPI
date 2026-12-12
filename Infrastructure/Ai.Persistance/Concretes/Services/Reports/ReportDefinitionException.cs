using System;

namespace Ai.Persistance.Concretes.Services.Reports;

/// <summary>Rapor tarifi uygulanamıyor (bilinmeyen kolon, sayı olmayan kolonun toplamı …). Mesaj AI'a ya da kullanıcıya gösterilir.</summary>
public sealed class ReportDefinitionException(string message) : Exception(message);
