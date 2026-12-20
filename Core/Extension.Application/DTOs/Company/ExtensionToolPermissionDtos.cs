using System;
using System.Collections.Generic;
using System.Linq;

namespace Extension.Application.DTOs.Company;

/// <summary>Araç İzinleri ekranı: eklentilere göre AI araçları ve şirketin izinleri.</summary>
/// <param name="CanManageGlobal">Kullanıcı Sistem Yöneticisi mi (genel aç / kapa ve varsayılanı değiştirebilir).</param>
public record ExtensionToolPermissionsResponse(
    bool CanManageGlobal,
    List<ExtensionToolPermissionGroupResponse> Extensions);

/// <param name="IsConnected">Eklenti kullanıcının şirketinde açık mı.</param>
public record ExtensionToolPermissionGroupResponse(
    Guid ExtensionId,
    string ExtensionName,
    string? CategoryName,
    bool IsConnected,
    List<ExtensionToolPermissionResponse> Tools);

/// <param name="Title">Müşterinin diliyle araç adı.</param>
/// <param name="ToolName">Aracın koddaki adı; yalnız Sistem Yöneticisi'ne döner.</param>
/// <param name="ToolType"><c>READ</c> ya da <c>WRITE</c>.</param>
/// <param name="IsActive">Araç genel olarak açık mı; kapalıysa hiçbir şirkette kullanılmaz.</param>
/// <param name="IsAllowedByDefault">Seçim yapmamış şirketlerde araç açık mı.</param>
/// <param name="IsAllowed">Kullanıcının şirketinde araca izin var mı (şirketin seçimi, yoksa varsayılan).</param>
public record ExtensionToolPermissionResponse(
    Guid Id,
    string Title,
    string? ToolName,
    string ToolType,
    bool IsActive,
    bool IsAllowedByDefault,
    bool IsAllowed);

/// <summary>Kullanıcının şirketi için aracın izni.</summary>
public record SetExtensionToolPermissionRequest(Guid ToolId, bool IsAllowed);

/// <summary>Aracın bütün şirketleri ilgilendiren ayarı (yalnız Sistem Yöneticisi).</summary>
public record SetExtensionToolGlobalRequest(Guid ToolId, bool IsActive, bool IsAllowedByDefault);

/// <summary>Şirketin bir eklentide sohbette kullanabildiği ve kullanamadığı araçlar.</summary>
public record ExtensionToolAccess(
    IReadOnlySet<string> AllowedToolNames,
    IReadOnlyList<ExtensionClosedTool> ClosedTools)
{
    /// <summary>
    /// Araç kapatılmış. Kaydı henüz olmayan araç kapalı sayılmaz: Nebim araçları, kayıtları API açılırken yazılmadan önce de çalışır.
    /// </summary>
    public bool IsClosed(string toolName) => ClosedTools.Any(tool => tool.ToolName.Equals(toolName, StringComparison.OrdinalIgnoreCase));
}

/// <param name="CanCompanyEnable">Araç genel olarak açık, yalnız şirkette kapalı: şirket Araç İzinleri'nden açabilir.</param>
public record ExtensionClosedTool(string ToolName, string Title, bool CanCompanyEnable);
