using System;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Billing;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Storefront.Application.DTOs.Chat;
using Storefront.Application.DTOs.Payment;
using Storefront.Application.Repositories;
using Storefront.Application.Services;
using Storefront.Domain.Constants;
using Storefront.Domain.Entities;
using Storefront.Domain.Exceptions;

namespace Storefront.Persistance.Concretes.Services;

/// <inheritdoc />
public class StorefrontPaymentAccountService(
    IStorefrontRepository<StorefrontPaymentAccount> accountRepository,
    IStorefrontReferenceRepository referenceRepository,
    IPayTrClient payTrClient,
    IOptions<StorefrontChatOptions> options) : IStorefrontPaymentAccountService
{
    private const int MaxMerchantIdLength = 50;
    private const int MaxSecretLength = 100;
    private const int MaxInstallmentLimit = 12;

    private readonly StorefrontChatOptions _options = options.Value;

    /// <inheritdoc />
    public async Task<StorefrontPaymentAccountResponse> GetAsync(Guid userId, CancellationToken cancellationToken = default)
        => ToResponse(await FindAsync(await RequireCompanyIdAsync(userId, cancellationToken), cancellationToken));

    /// <inheritdoc />
    public async Task<StorefrontPaymentAccountResponse> SaveAsync(
        Guid userId, SaveStorefrontPaymentAccountRequest request, string? clientIp, CancellationToken cancellationToken = default)
    {
        var companyId = await RequireCompanyIdAsync(userId, cancellationToken);
        if (request.MaxInstallment is < 0 or > MaxInstallmentLimit)
            throw StorefrontErrors.MaxInstallmentInvalid;

        var account = await FindAsync(companyId, cancellationToken);
        var merchantId = Require(request.MerchantId, null, "Mağaza no", MaxMerchantIdLength);
        // Anahtarlar mağaza numarasına aittir: numara değiştiyse yeniden girilir.
        var current = account?.MerchantId == merchantId ? account : null;
        var merchantKey = Require(request.MerchantKey, current?.MerchantKey, "Mağaza parolası", MaxSecretLength);
        var merchantSalt = Require(request.MerchantSalt, current?.MerchantSalt, "Mağaza gizli anahtarı", MaxSecretLength);

        await VerifyAsync(new PayTrAccount(merchantId, merchantKey, merchantSalt, IsTestMode: true), clientIp, cancellationToken);

        var now = DateTime.UtcNow;
        if (account is null)
        {
            account = new StorefrontPaymentAccount
            {
                Id = Guid.NewGuid(),
                CompanyId = companyId,
                ProviderCode = StorefrontCodes.PaymentProviders.PayTr,
                CreatedUserId = userId,
                CreatedDate = now,
            };
            await accountRepository.AddAsync(account);
        }

        account.MerchantId = merchantId;
        account.MerchantKey = merchantKey;
        account.MerchantSalt = merchantSalt;
        account.IsTestMode = request.IsTestMode;
        account.MaxInstallment = request.MaxInstallment;
        account.LastUpdatedUserId = userId;
        account.UpdatedDate = now;
        await accountRepository.SaveChangesAsync();
        return ToResponse(account);
    }

    /// <summary>
    /// Bilgiler doğru mu: 1 TL'lik deneme formu açtırılır, kimseye gösterilmez. Yanlış bilgi müşteri ödeme yaparken değil
    /// burada anlaşılır.
    /// </summary>
    private async Task VerifyAsync(PayTrAccount account, string? clientIp, CancellationToken cancellationToken)
    {
        var form = await payTrClient.CreateFormAsync(account, new PayTrFormRequest(
            Guid.NewGuid().ToString("N"),
            "test@example.com",
            string.IsNullOrWhiteSpace(clientIp) ? "127.0.0.1" : clientIp,
            "Bağlantı denemesi",
            "05000000000",
            "Bağlantı denemesi",
            "Bağlantı denemesi",
            1m,
            _options.ApiBaseUrl), cancellationToken);
        if (form.Url is null)
            throw form.Error is null ? StorefrontErrors.PaymentAccountUnreachable : StorefrontErrors.PaymentAccountRejected(form.Error);
    }

    /// <summary>Yazılan değer; boşsa kayıtlı olan. İkisi de yoksa ya da uzunsa hata.</summary>
    private static string Require(string? value, string? saved, string field, int maxLength)
    {
        var text = string.IsNullOrWhiteSpace(value) ? saved : value.Trim();
        return string.IsNullOrEmpty(text) || text.Length > maxLength
            ? throw StorefrontErrors.PaymentAccountFieldInvalid(field, maxLength)
            : text;
    }

    private Task<StorefrontPaymentAccount?> FindAsync(Guid companyId, CancellationToken cancellationToken)
        => accountRepository
            .GetWhere(a => a.CompanyId == companyId && a.ProviderCode == StorefrontCodes.PaymentProviders.PayTr)
            .FirstOrDefaultAsync(cancellationToken);

    private StorefrontPaymentAccountResponse ToResponse(StorefrontPaymentAccount? account)
        => new(
            account is not null,
            account?.MerchantId,
            account?.IsTestMode ?? true,
            account?.MaxInstallment ?? 1,
            $"{_options.ApiBaseUrl.TrimEnd('/')}/storefront-payment/paytr-callback",
            account?.UpdatedDate);

    private async Task<Guid> RequireCompanyIdAsync(Guid userId, CancellationToken cancellationToken)
        => await referenceRepository.GetUserCompanyIdAsync(userId, cancellationToken)
            ?? throw StorefrontErrors.CompanyNotResolved;
}
