#nullable enable

using System;
using System.Collections.Generic;

namespace Application.DTOs.ReleaseNote;

/// <summary>
/// Sürüm notunun ait olduğu uygulama.
/// </summary>
public static class ReleaseNoteTargets
{
    public const string Client = "Client";
    public const string Api = "Api";

    public static readonly IReadOnlyList<string> All = new[] { Client, Api };
}

/// <summary>
/// Sürüm notu.
/// </summary>
/// <param name="Target">"Client" ya da "Api".</param>
/// <param name="Content">Ekran adı başlık, altında "- " ile maddeler.</param>
/// <param name="IsEditedInPanel">Panelden eklendi / düzeltildiyse yayın aracı notu değiştirmez.</param>
public record ReleaseNoteResponse(
    Guid Id,
    string Target,
    string Version,
    DateTime? ReleaseDate,
    string Content,
    bool IsEditedInPanel,
    DateTime UpdatedDate);

/// <summary>
/// Sürüm notu listesi isteği.
/// </summary>
/// <param name="Target">"Client" ya da "Api"; boşsa ikisi de.</param>
public record ReleaseNoteListRequest(string? Target);

/// <summary>
/// Panelden sürüm notu ekleme / düzeltme isteği.
/// </summary>
/// <param name="Id">Düzeltilen not; yeni not için boş.</param>
public record SaveReleaseNoteRequest(
    Guid? Id,
    string Target,
    string Version,
    DateTime? ReleaseDate,
    string Content);

/// <summary>
/// Sürüm notu silme isteği.
/// </summary>
public record DeleteReleaseNoteRequest(Guid Id);

/// <summary>
/// Oturumdaki kullanıcının sürüm notlarını değiştirip değiştiremeyeceği.
/// </summary>
public record ReleaseNoteAccessResponse(bool CanManage);

/// <summary>
/// Yayın aracının gönderdiği bir not dosyası (v&lt;sürüm&gt;.txt).
/// </summary>
/// <param name="Version">Sürüm numarası (ör. 1.0.0.12).</param>
/// <param name="Text">Dosyanın içeriği: ilk satır "Sürüm 1.0.0.12 - 30.11.2026 01:35", sonra not metni.</param>
public record DeployReleaseNote(string Version, string Text);

/// <summary>
/// Yayınla gelen notların veritabanına yazılma sonucu.
/// </summary>
/// <param name="KeptCount">Panelden düzeltildiği için dosyadakiyle değiştirilmeyen not sayısı.</param>
public record ReleaseNoteSyncResult(int InsertedCount, int UpdatedCount, int KeptCount);
