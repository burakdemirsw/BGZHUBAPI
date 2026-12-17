#nullable enable

using System;
using System.IO;

namespace Ai.Application.DTOs.Chat;

/// <summary>Sohbete eklenebilen dosya türleri.</summary>
public static class AiChatFileKinds
{
    public const string Image = "image";
    public const string Pdf = "pdf";

    /// <summary>Excel ve CSV.</summary>
    public const string Sheet = "sheet";
    public const string Document = "document";
    public const string Text = "text";
}

/// <summary>Yüklenen dosya.</summary>
/// <param name="Content">Baştan okunabilir akış.</param>
public sealed record AiChatUploadFile(string FileName, long Length, Stream Content);

/// <summary>Sohbete eklenen dosya.</summary>
/// <param name="Kind">Dosyanın türü (<see cref="AiChatFileKinds"/>).</param>
/// <param name="PageCount">PDF'te sayfa, Excel'de çalışma sayfası sayısı; diğerlerinde null.</param>
public sealed record AiChatAttachmentResponse(Guid Id, string FileName, string Kind, long FileSize, string Url, int? PageCount);

/// <summary>İndirilecek sohbet dosyası.</summary>
public sealed record AiChatAttachmentFile(string FileName, string ContentType, byte[] Content);
