using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Api.Common.Models;
using Extension.Application.DTOs.Marketplace;
using Extension.Application.Services.Marketplace;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers.Extension;

/// <summary>
/// n11 entegrasyonuna doğrudan HTTP erişimi: sipariş, fatura linki, ürün, fiyat/stok, kategori, müşteri soruları ve iadeler.
/// Tüm uçlar <see cref="ExtensionRequest{TPayload}"/> (CompanyId + Payload) alır.
/// </summary>
[Authorize(AuthenticationSchemes = "Admin")]
[ApiController]
[Route("api/extension/n11")]
public class N11Controller : ControllerBase
{
    private readonly IN11Service _n11Service;

    public N11Controller(IN11Service n11Service)
    {
        _n11Service = n11Service;
    }

    // ══════════════════════════════════════════════════════════════
    // Sipariş
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Sipariş paketlerini tarih, durum, sipariş/paket numarası filtreleriyle listeler.
    /// </summary>
    [HttpPost("orders")]
    public async Task<ActionResult<ApiResponse<N11OrderPage>>> GetOrdersAsync(
        [FromBody] ExtensionRequest<N11OrderQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11OrderPage>.Fail(error, 400));

        var result = await _n11Service.GetOrdersAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11OrderPage>.Success(result));
    }

    /// <summary>
    /// Siparişe fatura linki kaydeder (önceki link yenisiyle değişir).
    /// </summary>
    [HttpPost("orders/invoice-link")]
    public async Task<ActionResult<ApiResponse<N11InvoiceLinkResponse>>> SaveInvoiceLinkAsync(
        [FromBody] ExtensionRequest<N11InvoiceLinkRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11InvoiceLinkResponse>.Fail(error, 400));

        var result = await _n11Service.SaveInvoiceLinkAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11InvoiceLinkResponse>.Success(result));
    }

    /// <summary>
    /// n11faturam faturasının görüntüleme linkini üretip siparişe kaydeder.
    /// </summary>
    [HttpPost("orders/n11faturam-invoice-link")]
    public async Task<ActionResult<ApiResponse<N11InvoiceLinkResponse>>> SaveN11FaturamInvoiceLinkAsync(
        [FromBody] ExtensionRequest<N11FaturamInvoiceLinkRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11InvoiceLinkResponse>.Fail(error, 400));

        var result = await _n11Service.SaveN11FaturamInvoiceLinkAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11InvoiceLinkResponse>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════
    // Ürün
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Satıcı ürünlerini filtrelerle listeler.
    /// </summary>
    [HttpPost("products")]
    public async Task<ActionResult<ApiResponse<N11ProductPage>>> GetProductsAsync(
        [FromBody] ExtensionRequest<N11ProductQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11ProductPage>.Fail(error, 400));

        var result = await _n11Service.GetProductsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11ProductPage>.Success(result));
    }

    /// <summary>
    /// Stok kodu bazında fiyat/stok günceller; task id döner.
    /// </summary>
    [HttpPost("products/price-stock")]
    public async Task<ActionResult<ApiResponse<N11ProductTaskResponse>>> UpdatePriceAndStockAsync(
        [FromBody] ExtensionRequest<N11PriceStockUpdateRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11ProductTaskResponse>.Fail(error, 400));

        var result = await _n11Service.UpdatePriceAndStockAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11ProductTaskResponse>.Success(result));
    }

    /// <summary>
    /// Ürün task'ının SKU bazlı sonucunu getirir.
    /// </summary>
    [HttpPost("products/task-detail")]
    public async Task<ActionResult<ApiResponse<N11TaskDetailResponse>>> GetTaskDetailAsync(
        [FromBody] ExtensionRequest<N11TaskDetailQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11TaskDetailResponse>.Fail(error, 400));

        var result = await _n11Service.GetTaskDetailAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11TaskDetailResponse>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════
    // Kategori
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// n11 kategori ağacının tamamını getirir.
    /// </summary>
    [HttpPost("categories")]
    public async Task<ActionResult<ApiResponse<N11CategoryTree>>> GetCategoriesAsync(
        [FromBody] ExtensionRequest request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11CategoryTree>.Fail(error, 400));

        var result = await _n11Service.GetCategoriesAsync(request.CompanyId, cancellationToken);
        return Ok(ApiResponse<N11CategoryTree>.Success(result));
    }

    /// <summary>
    /// Kategori ağacında ada göre arar.
    /// </summary>
    [HttpPost("categories/search")]
    public async Task<ActionResult<ApiResponse<List<N11CategoryMatch>>>> SearchCategoriesAsync(
        [FromBody] ExtensionRequest<N11CategorySearchQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<N11CategoryMatch>>.Fail(error, 400));

        var result = await _n11Service.SearchCategoriesAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<List<N11CategoryMatch>>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════
    // Müşteri soruları
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// Müşteri sorularını listeler.
    /// </summary>
    [HttpPost("customer-questions")]
    public async Task<ActionResult<ApiResponse<N11QuestionListResponse>>> GetCustomerQuestionsAsync(
        [FromBody] ExtensionRequest<N11QuestionQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11QuestionListResponse>.Fail(error, 400));

        var result = await _n11Service.GetCustomerQuestionsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11QuestionListResponse>.Success(result));
    }

    /// <summary>
    /// Müşteri sorusunun detayını getirir.
    /// </summary>
    [HttpPost("customer-questions/detail")]
    public async Task<ActionResult<ApiResponse<N11QuestionDetail>>> GetCustomerQuestionDetailAsync(
        [FromBody] ExtensionRequest<N11QuestionDetailQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11QuestionDetail>.Fail(error, 400));

        var result = await _n11Service.GetCustomerQuestionDetailAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11QuestionDetail>.Success(result));
    }

    /// <summary>
    /// Müşteri sorusunu yanıtlar.
    /// </summary>
    [HttpPost("customer-questions/answer")]
    public async Task<ActionResult<ApiResponse<N11OperationResponse>>> AnswerCustomerQuestionAsync(
        [FromBody] ExtensionRequest<N11AnswerQuestionRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11OperationResponse>.Fail(error, 400));

        var result = await _n11Service.AnswerCustomerQuestionAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11OperationResponse>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════
    // İade
    // ══════════════════════════════════════════════════════════════

    /// <summary>
    /// İade taleplerini listeler.
    /// </summary>
    [HttpPost("claims")]
    public async Task<ActionResult<ApiResponse<N11ClaimListResponse>>> GetClaimsAsync(
        [FromBody] ExtensionRequest<N11ClaimQuery> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11ClaimListResponse>.Fail(error, 400));

        var result = await _n11Service.GetClaimsAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11ClaimListResponse>.Success(result));
    }

    /// <summary>
    /// İade ret nedenlerini getirir.
    /// </summary>
    [HttpPost("claims/deny-reasons")]
    public async Task<ActionResult<ApiResponse<List<N11ReasonType>>>> GetClaimDenyReasonsAsync(
        [FromBody] ExtensionRequest request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<N11ReasonType>>.Fail(error, 400));

        var result = await _n11Service.GetClaimDenyReasonsAsync(request.CompanyId, cancellationToken);
        return Ok(ApiResponse<List<N11ReasonType>>.Success(result));
    }

    /// <summary>
    /// İade erteleme nedenlerini getirir.
    /// </summary>
    [HttpPost("claims/pending-reasons")]
    public async Task<ActionResult<ApiResponse<List<N11ReasonType>>>> GetClaimPendingReasonsAsync(
        [FromBody] ExtensionRequest request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<List<N11ReasonType>>.Fail(error, 400));

        var result = await _n11Service.GetClaimPendingReasonsAsync(request.CompanyId, cancellationToken);
        return Ok(ApiResponse<List<N11ReasonType>>.Success(result));
    }

    /// <summary>
    /// İade talebini onaylar.
    /// </summary>
    [HttpPost("claims/approve")]
    public async Task<ActionResult<ApiResponse<N11OperationResponse>>> ApproveClaimAsync(
        [FromBody] ExtensionRequest<N11ApproveClaimRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11OperationResponse>.Fail(error, 400));

        var result = await _n11Service.ApproveClaimAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11OperationResponse>.Success(result));
    }

    /// <summary>
    /// İade talebini reddeder.
    /// </summary>
    [HttpPost("claims/deny")]
    public async Task<ActionResult<ApiResponse<N11OperationResponse>>> DenyClaimAsync(
        [FromBody] ExtensionRequest<N11DenyClaimRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11OperationResponse>.Fail(error, 400));

        var result = await _n11Service.DenyClaimAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11OperationResponse>.Success(result));
    }

    /// <summary>
    /// İade talebini erteler.
    /// </summary>
    [HttpPost("claims/pend")]
    public async Task<ActionResult<ApiResponse<N11OperationResponse>>> PendClaimAsync(
        [FromBody] ExtensionRequest<N11PendClaimRequest> request,
        CancellationToken cancellationToken)
    {
        if (Validate(request) is { } error)
            return BadRequest(ApiResponse<N11OperationResponse>.Fail(error, 400));

        var result = await _n11Service.PendClaimAsync(request.CompanyId, request.Payload, cancellationToken);
        return Ok(ApiResponse<N11OperationResponse>.Success(result));
    }

    // ══════════════════════════════════════════════════════════════
    // Yardımcılar
    // ══════════════════════════════════════════════════════════════

    private static string? Validate(ExtensionRequest? request)
        => request is null || request.CompanyId == Guid.Empty ? "CompanyId zorunludur." : null;

    private static string? Validate<TPayload>(ExtensionRequest<TPayload>? request)
    {
        if (request is null || request.CompanyId == Guid.Empty)
            return "CompanyId zorunludur.";

        return request.Payload is null ? "Payload zorunludur." : null;
    }
}
