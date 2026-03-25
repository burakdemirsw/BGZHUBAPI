using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Application.Repositories;
using Application.Services;

namespace Persistance.Concretes.Services.Ai.AiChatServices.Validators;

/// <summary>
/// Firmanın Products tablosunda aktif ürünü yoksa AI yanıt üretmesini engeller.
/// </summary>
public sealed class CompanyProductsValidator : IAiChatValidator
{
    private readonly IProductRepository _productRepository;
    private readonly ILogger<CompanyProductsValidator> _logger;

    public int Order => 2;

    public CompanyProductsValidator(
        IProductRepository productRepository,
        ILogger<CompanyProductsValidator> logger)
    {
        _productRepository = productRepository;
        _logger = logger;
    }

    public async Task<AiChatValidationResult?> ValidateAsync(AiChatRequest request)
    {
        var hasProducts = await _productRepository
            .GetWhere(p => p.CompanyId == request.CompanyId && p.IsActive, tracking: false)
            .AnyAsync();

        if (!hasProducts)
        {
            _logger.LogWarning(
                "Firmaya ait aktif ürün bulunamadı, AI yanıt üretilmeyecek: CompanyId={CompanyId}",
                request.CompanyId);

            return new AiChatValidationResult(
                true,
                "NO_PRODUCTS",
                $"CompanyId={request.CompanyId} için aktif ürün bulunamadı.",
                "Firmaya ait ürün bulunamadı.",
                new AiChatResponse(
                    false,
                    "Henüz sisteme tanımlı ürününüz bulunmamaktadır. Lütfen önce ürünlerinizi yükleyin.",
                    null,
                    null, null, null, null, null));
        }

        return null;
    }
}
