using Ai.Application.DTOs.Message;
using Api.Common;
using Application.DTOs.Common;
using Api.Common.Models;
using Ai.Application.Repositories;
using Application.Services;
using Ai.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Api.Controllers;

/// <summary>
/// AI sohbet mesajlarının genel kayıt uçları. Hiçbir ekran kullanmıyor ve şirket ayrımı yapmıyor (her şirketin mesajını
/// okur / yazar); bu yüzden yalnız Sistem Yöneticisi'ne açıktır. Ekranlar mesajları kendi uçlarından (şirket denetimli) okur.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[SystemAdminRequired]
[ApiController]
[Route("api/[controller]")]
public class MessagesController : ControllerBase
{
    private readonly IMessageService _messageService;
    private readonly IFileUploadService _fileUploadService;
    private readonly IConversationRepository _conversationRepository;

    // Güvenli dosya uzantıları
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        // Görseller
        ".jpg", ".jpeg", ".png", ".gif", ".webp", ".svg", ".bmp",
        // Belgeler
        ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".csv",
        // Video
        ".mp4", ".webm", ".mov", ".avi",
        // Ses
        ".mp3", ".wav", ".ogg"
    };

    // Maksimum dosya boyutu (50 MB)
    private const long MaxFileSize = 50 * 1024 * 1024;

    public MessagesController(
        IMessageService messageService,
        IFileUploadService fileUploadService,
        IConversationRepository conversationRepository)
    {
        _messageService = messageService;
        _fileUploadService = fileUploadService;
        _conversationRepository = conversationRepository;
    }

    /// <summary>
    /// Mesajları sayfalanmış olarak getirir.
    /// </summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<MessageResponse>>>> GetPaged([FromBody] PaginationRequest request, CancellationToken cancellationToken)
    {
        var data = await _messageService.GetPagedAsync(request);
        return Ok(ApiResponse<PagedResult<MessageResponse>>.Success(data));
    }

    /// <summary>
    /// Id'ye göre mesaj getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<MessageResponse>>> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var data = await _messageService.GetByIdAsync(id);
        return Ok(ApiResponse<MessageResponse>.Success(data));
    }

    /// <summary>
    /// Konuşmaya ait mesajları getirir.
    /// </summary>
    [HttpGet("by-conversation/{conversationId:guid}")]
    public async Task<ActionResult<ApiResponse<List<MessageResponse>>>> GetByConversationIdAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        var data = await _messageService.GetByConversationIdAsync(conversationId);
        return Ok(ApiResponse<List<MessageResponse>>.Success(data));
    }

    /// <summary>
    /// Konuşmaya ait okunmamış mesajları getirir.
    /// </summary>
    [HttpGet("unread/by-conversation/{conversationId:guid}")]
    public async Task<ActionResult<ApiResponse<List<MessageResponse>>>> GetUnreadByConversationIdAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        var data = await _messageService.GetUnreadByConversationIdAsync(conversationId);
        return Ok(ApiResponse<List<MessageResponse>>.Success(data));
    }

    /// <summary>
    /// Yeni mesaj oluşturur (metin veya dosya ile).
    /// Desteklenen uzantılar: jpg, jpeg, png, gif, webp, svg, bmp, pdf, doc, docx, xls, xlsx, ppt, pptx, txt, csv, mp4, webm, mov, avi, mp3, wav, ogg
    /// Maksimum dosya boyutu: 50 MB
    /// </summary>
    [HttpPost]
    [RequestSizeLimit(MaxFileSize)]
    public async Task<ActionResult<ApiResponse<MessageResponse>>> CreateAsync(
        [FromForm] CreateMessageFormRequest request,
        CancellationToken ct = default)
    {
        string? fileUrl = null;
        string? fileType = null;

        // Dosya varsa yükle
        if (request.File is { Length: > 0 })
        {
            // Dosya boyutu kontrolü
            if (request.File.Length > MaxFileSize)
            {
                return Ok(ApiResponse<MessageResponse>.Fail(
                    $"Dosya boyutu maksimum {MaxFileSize / (1024 * 1024)} MB olabilir.", 400));
            }

            // Uzantı kontrolü
            var extension = Path.GetExtension(request.File.FileName);
            if (string.IsNullOrEmpty(extension) || !AllowedExtensions.Contains(extension))
            {
                return Ok(ApiResponse<MessageResponse>.Fail(
                    $"Desteklenmeyen dosya uzantısı: {extension}. İzin verilen: {string.Join(", ", AllowedExtensions)}", 400));
            }

            // CompanyId'yi conversation'dan al
            var conversation = request.ConversationId.HasValue
                ? await _conversationRepository
                    .GetWhere(c => c.Id == request.ConversationId.Value, tracking: false)
                    .Select(c => new { c.CompanyId })
                    .FirstOrDefaultAsync(ct)
                : null;

            if (conversation is null)
            {
                return Ok(ApiResponse<MessageResponse>.Fail("Konuşma bulunamadı.", 404));
            }

            // Dosyayı yükle
            await using var stream = request.File.OpenReadStream();
            var uploadResult = await _fileUploadService.UploadFileAsync(
                stream,
                request.File.FileName,
                request.File.ContentType,
                conversation.CompanyId,
                FileUploadCategory.Conversation,
                request.ConversationId,
                ct);

            if (!uploadResult.Success)
            {
                return Ok(ApiResponse<MessageResponse>.Fail(
                    uploadResult.Error ?? "Dosya yüklenirken hata oluştu.", 400));
            }

            fileUrl = uploadResult.Url;
            fileType = request.File.ContentType;
        }

        // Mesaj oluştur
        var messageRequest = new CreateMessageRequest(
            ConversationId: request.ConversationId,
            MessageContent: request.MessageContent,
            File: fileUrl,
            FileType: fileType,
            Source: request.CreatedUserId.HasValue ? "operator" : "customer",
            CreatedUserId: request.CreatedUserId
        );

        var data = await _messageService.CreateAsync(messageRequest);
        var response = ApiResponse<MessageResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Yeni mesaj oluşturur (dosya ile birlikte).
    /// Desteklenen uzantılar: jpg, jpeg, png, gif, webp, svg, bmp, pdf, doc, docx, xls, xlsx, ppt, pptx, txt, csv, mp4, webm, mov, avi, mp3, wav, ogg
    /// Maksimum dosya boyutu: 50 MB
    /// </summary>
    [HttpPost("with-file")]
    [RequestSizeLimit(MaxFileSize)]
    public async Task<ActionResult<ApiResponse<MessageResponse>>> CreateWithFileAsync(
        [FromForm] CreateMessageWithFileRequest request,
        CancellationToken ct = default)
    {
        string? fileUrl = null;

        // Dosya varsa yükle
        if (request.File is { Length: > 0 })
        {
            // Dosya boyutu kontrolü
            if (request.File.Length > MaxFileSize)
            {
                return Ok(ApiResponse<MessageResponse>.Fail(
                    $"Dosya boyutu maksimum {MaxFileSize / (1024 * 1024)} MB olabilir.", 400));
            }

            // Uzantı kontrolü
            var extension = Path.GetExtension(request.File.FileName);
            if (string.IsNullOrEmpty(extension) || !AllowedExtensions.Contains(extension))
            {
                return Ok(ApiResponse<MessageResponse>.Fail(
                    $"Desteklenmeyen dosya uzantısı: {extension}. İzin verilen: {string.Join(", ", AllowedExtensions)}", 400));
            }

            // CompanyId'yi conversation'dan al
            var conversation = await _conversationRepository
                .GetWhere(c => c.Id == request.ConversationId, tracking: false)
                .Select(c => new { c.CompanyId })
                .FirstOrDefaultAsync(ct);

            if (conversation is null)
            {
                return Ok(ApiResponse<MessageResponse>.Fail("Konuşma bulunamadı.", 404));
            }

            // Dosyayı yükle
            await using var stream = request.File.OpenReadStream();
            var uploadResult = await _fileUploadService.UploadFileAsync(
                stream,
                request.File.FileName,
                request.File.ContentType,
                conversation.CompanyId,
                FileUploadCategory.Conversation,
                request.ConversationId,
                ct);

            if (!uploadResult.Success)
            {
                return Ok(ApiResponse<MessageResponse>.Fail(
                    uploadResult.Error ?? "Dosya yüklenirken hata oluştu.", 400));
            }

            fileUrl = uploadResult.Url;
        }

        // Mesaj oluştur
        var messageRequest = new CreateMessageRequest(
            ConversationId: request.ConversationId,
            MessageContent: request.MessageContent,
            File: fileUrl,
            FileType: request.File?.ContentType,
            Source: request.CreatedUserId.HasValue ? "operator" : "customer",
            CreatedUserId: request.CreatedUserId
        );

        var data = await _messageService.CreateAsync(messageRequest);
        var response = ApiResponse<MessageResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mesajı günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] UpdateMessageRequest request, CancellationToken cancellationToken)
    {
        await _messageService.UpdateAsync(id, request);
        return Ok(ApiResponse<object>.NoContent("Mesaj başarıyla güncellendi."));
    }

    /// <summary>
    /// Mesajı siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await _messageService.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("Mesaj başarıyla silindi."));
    }

    /// <summary>
    /// Mesajı okundu olarak işaretler.
    /// </summary>
    [HttpPost("{id:guid}/mark-read")]
    public async Task<ActionResult<ApiResponse<object>>> MarkAsReadAsync(Guid id, CancellationToken cancellationToken)
    {
        await _messageService.MarkAsReadAsync(id);
        return Ok(ApiResponse<object>.NoContent("Mesaj okundu olarak işaretlendi."));
    }
}

// ══════════════════════════════════════════════════════════════════════════════
// REQUEST DTOs
// ══════════════════════════════════════════════════════════════════════════════

/// <summary>
/// Form üzerinden mesaj oluşturma isteği (dosya destekli).
/// </summary>
public class CreateMessageFormRequest
{
    /// <summary>
    /// Konuşma ID'si.
    /// </summary>
    public Guid? ConversationId { get; set; }

    /// <summary>
    /// Mesaj içeriği.
    /// </summary>
    public string? MessageContent { get; set; }

    /// <summary>
    /// Yüklenecek dosya.
    /// </summary>
    public IFormFile? File { get; set; }

    /// <summary>
    /// Oluşturan kullanıcı ID'si.
    /// </summary>
    public Guid? CreatedUserId { get; set; }
}

/// <summary>
/// Dosya ile mesaj oluşturma isteği.
/// </summary>
public class CreateMessageWithFileRequest
{
    /// <summary>
    /// Konuşma ID'si.
    /// </summary>
    public Guid? ConversationId { get; set; }

    /// <summary>
    /// Mesaj içeriği.
    /// </summary>
    public string? MessageContent { get; set; }

    /// <summary>
    /// Yüklenecek dosya.
    /// </summary>
    public IFormFile? File { get; set; }

    /// <summary>
    /// Oluşturan kullanıcı ID'si.
    /// </summary>
    public Guid? CreatedUserId { get; set; }
}
