using System;
using System.Linq;
using System.Text;

namespace Extension.Persistance.Concretes.Services.Erp.Nebim.Setup;

/// <summary>Yalnız API'nin kendi kurulumunun çalıştırabildiği prosedürler.</summary>
internal static class NebimReservedProcedures
{
    /// <summary>
    /// SQL Server adı karşılaştırırken büyük / küçük harfi, aksanı ve görünmeyen karakterleri yok sayabilir; ad bunlardan
    /// arındırılıp aranır ki farklı yazılarak denetim aşılamasın.
    /// </summary>
    internal static bool IsReserved(string procedureName)
    {
        var name = new string(procedureName
            .Replace('ı', 'i')
            .Normalize(NormalizationForm.FormKD)
            .ToLowerInvariant()
            .Where(character => char.IsAsciiLetterOrDigit(character) || character == '_')
            .ToArray());

        return name.Contains(NebimProcedurePackage.InstallerName, StringComparison.Ordinal);
    }
}
