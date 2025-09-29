using Microsoft.EntityFrameworkCore;
using WalletService.Data;
using WalletService.Models;
using WalletService.Models.Configurations;
using WalletService.Enums;
using WalletService.Interfaces.Repositories;
using WalletService.Interfaces.Services;
using WalletService.DTOs;
using Microsoft.Extensions.Options;

namespace WalletService.Services;

public class WalletService(IWalletRepository repository, ILockService lockService, ICacheService cache, IOptions<CacheOptions> cacheOptions, IOptions<LockingOptions> lockingOptions, IOptions<TransactionOptions> transactionOptions, ILogger<WalletService> logger) : IWalletService
{
    private readonly CacheOptions _cacheOptions = cacheOptions.Value;
    private readonly LockingOptions _lockingOptions = lockingOptions.Value;
    private readonly TransactionOptions _transactionOptions = transactionOptions.Value;
    private readonly ILogger<WalletService> _logger = logger;

    public async Task<Wallet> CreateWalletAsync(string userId)
    {
        _logger.LogInformation("Creating wallet for user {UserId}", userId);

        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("UserId cannot be null or empty");

        if (await repository.WalletExistsAsync(userId))
        {
            _logger.LogWarning("Wallet creation failed - wallet already exists for user {UserId}", userId);
            throw new InvalidOperationException("Wallet already exists for this user");
        }

        var wallet = await repository.CreateWalletAsync(userId);
        await cache.SetAsync($"wallet:{userId}", wallet);

        _logger.LogInformation("Wallet created successfully for user {UserId} with ID {WalletId}", userId, wallet.Id);
        return wallet;
    }

    public async Task<Wallet?> GetWalletAsync(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("UserId cannot be null or empty");

        var cached = await cache.GetAsync<Wallet>($"wallet:{userId}");
        if (cached != null) return cached;

        var wallet = await repository.GetWalletByUserIdAsync(userId);
        if (wallet != null)
        {
            await cache.SetAsync($"wallet:{userId}", wallet);
        }

        return wallet;
    }

    public async Task<decimal> GetWalletBalanceAsync(string userId)
    {
        var balanceKey = $"balance:{userId}";

        var cachedBalance = await cache.GetAsync<decimal?>(balanceKey);
        if (cachedBalance.HasValue) return cachedBalance.Value;

        var wallet = await GetWalletAsync(userId);
        if (wallet == null)
            throw new InvalidOperationException("Wallet not found");

        await cache.SetAsync(balanceKey, wallet.Balance);
        return wallet.Balance;
    }

    public async Task<List<Transaction>> ProcessTransactionsAsync(string userId, List<TransactionRequest> transactions)
    {
        _logger.LogInformation("Processing {TransactionCount} transactions for user {UserId}", transactions?.Count ?? 0, userId);

        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("UserId cannot be null or empty");

        if (transactions == null || !transactions.Any())
            throw new ArgumentException("At least one transaction is required");

        if (transactions.Count > _transactionOptions.MaxBatchSize)
            throw new ArgumentException($"Maximum {_transactionOptions.MaxBatchSize} transactions per batch");

        var validationResults = transactions.AsParallel().Select(t => new
        {
            Transaction = t,
            IsValid = t.Amount > 0
        }).ToList();

        if (validationResults.Any(r => !r.IsValid))
            throw new ArgumentException("All transaction amounts must be greater than zero");

        var wallet = await repository.GetWalletByUserIdAsync(userId);
        if (wallet == null)
        {
            _logger.LogWarning("Transaction processing failed - wallet not found for user {UserId}", userId);
            throw new InvalidOperationException("Wallet not found");
        }

        var lockKey = $"wallet:{wallet.Id}";
        _logger.LogDebug("Acquiring lock {LockKey} for wallet {WalletId}", lockKey, wallet.Id);
        var lockAcquired = await lockService.AcquireLockAsync(lockKey, TimeSpan.FromSeconds(_lockingOptions.DefaultTimeoutSeconds));

        if (!lockAcquired)
        {
            _logger.LogWarning("Failed to acquire lock {LockKey} for wallet {WalletId}", lockKey, wallet.Id);
            throw new InvalidOperationException("Unable to acquire lock for wallet operation");
        }

        try
        {

            var transactionEntities = transactions.AsParallel().Select(t => new Transaction
            {
                Id = Guid.NewGuid(),
                WalletId = wallet.Id,
                Amount = t.Amount,
                Type = t.Type,
                Description = t.Description,
                Timestamp = DateTime.UtcNow,
                IsValid = true
            }).ToList();

            var processedTransactions = await repository.ProcessTransactionBatchAsync(wallet.Id, transactionEntities);

            _logger.LogInformation("Successfully processed {ProcessedCount} transactions for wallet {WalletId}",
                processedTransactions.Count, wallet.Id);

            await cache.InvalidateWalletCacheAsync(userId);

            return processedTransactions;
        }
        finally
        {
            _logger.LogDebug("Releasing lock {LockKey} for wallet {WalletId}", lockKey, wallet.Id);
            await lockService.ReleaseLockAsync(lockKey);
        }
    }

    public async Task<Transaction> InvalidateTransactionAsync(Guid transactionId, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("Reason cannot be null or empty");

        var transaction = await repository.GetTransactionByIdAsync(transactionId);
        if (transaction == null)
            throw new InvalidOperationException("Transaction not found");

        var wallet = await repository.GetWalletByUserIdAsync(transaction.Wallet?.UserId ?? string.Empty);

        var lockKey = $"transaction:{transactionId}";
        var lockAcquired = await lockService.AcquireLockAsync(lockKey, TimeSpan.FromSeconds(_lockingOptions.DefaultTimeoutSeconds));

        if (!lockAcquired)
            throw new InvalidOperationException("Unable to acquire lock for transaction invalidation - Redis may be unavailable");

        try
        {
            var result = await repository.InvalidateTransactionAsync(transactionId, reason);

            if (wallet != null)
            {
                await cache.InvalidateWalletCacheAsync(wallet.UserId);
            }

            return result;
        }
        finally
        {
            await lockService.ReleaseLockAsync(lockKey);
        }
    }

    public async Task<List<Transaction>> ProcessTransactionsWithOptimisticConcurrencyAsync(string userId, List<TransactionRequest> transactions, byte[] expectedRowVersion)
    {
        _logger.LogInformation("Processing {TransactionCount} transactions for user {UserId} with optimistic concurrency", transactions?.Count ?? 0, userId);

        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("UserId cannot be null or empty");

        if (transactions == null || !transactions.Any())
            throw new ArgumentException("At least one transaction is required");

        if (transactions.Count > _transactionOptions.MaxBatchSize)
            throw new ArgumentException($"Maximum {_transactionOptions.MaxBatchSize} transactions per batch");

        var validationResults = transactions.AsParallel().Select(t => new
        {
            Transaction = t,
            IsValid = t.Amount > 0
        }).ToList();

        if (validationResults.Any(r => !r.IsValid))
            throw new ArgumentException("All transaction amounts must be greater than zero");

        var wallet = await repository.GetWalletByUserIdAsync(userId);
        if (wallet == null)
        {
            _logger.LogWarning("Transaction processing failed - wallet not found for user {UserId}", userId);
            throw new InvalidOperationException("Wallet not found");
        }

        var transactionEntities = transactions.AsParallel().Select(t => new Transaction
        {
            Id = Guid.NewGuid(),
            WalletId = wallet.Id,
            Amount = t.Amount,
            Type = t.Type,
            Description = t.Description,
            Timestamp = DateTime.UtcNow,
            IsValid = true
        }).ToList();

        var processedTransactions = await repository.ProcessTransactionBatchWithOptimisticConcurrencyAsync(wallet.Id, transactionEntities, expectedRowVersion);

        _logger.LogInformation("Successfully processed {ProcessedCount} transactions for wallet {WalletId} with optimistic concurrency",
            processedTransactions.Count, wallet.Id);

        await cache.InvalidateWalletCacheAsync(userId);

        return processedTransactions;
    }

}