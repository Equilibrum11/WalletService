using Microsoft.EntityFrameworkCore;
using WalletService.Data;
using WalletService.Models;
using WalletService.Enums;
using WalletService.Interfaces.Repositories;
using WalletService.Services;
using WalletService.Interfaces.Services;

namespace WalletService.Repositories;

public class WalletRepository : IWalletRepository
{
    private readonly WalletDbContext _context;
    private readonly IRetryPolicyService _retryPolicy;

    public WalletRepository(WalletDbContext context, IRetryPolicyService retryPolicy)
    {
        _context = context;
        _retryPolicy = retryPolicy;
    }

    public async Task<Wallet?> GetWalletByUserIdAsync(string userId)
    {
        return await _retryPolicy.ExecuteAsync(() =>
            _context.Wallets
                .AsNoTracking()
                .FirstOrDefaultAsync(w => w.UserId == userId),
            RetryType.Database
        );
    }

    public async Task<Wallet> CreateWalletAsync(string userId)
    {
        var wallet = new Wallet
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Balance = 0m,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _context.Wallets.Add(wallet);
        await _context.SaveChangesAsync();
        return wallet;
    }

    public async Task<Transaction> CreateTransactionAsync(Transaction transaction)
    {
        _context.Transactions.Add(transaction);
        await _context.SaveChangesAsync();
        return transaction;
    }

    public async Task<bool> WalletExistsAsync(string userId)
    {
        return await _context.Wallets
            .AsNoTracking()
            .AnyAsync(w => w.UserId == userId);
    }

    public async Task<decimal> ComputeWalletBalanceAsync(Guid walletId)
    {
        var wallet = await _context.Wallets
            .AsNoTracking()
            .Where(w => w.Id == walletId)
            .FirstOrDefaultAsync();

        return wallet?.Balance ?? 0m;
    }

    public async Task<Transaction> CreateTransactionAndUpdateBalanceAsync(Transaction transaction, decimal balanceChange)
    {
        return await _retryPolicy.ExecuteAsync(async () =>
        {
            using var dbTransaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var wallet = await _context.Wallets
                    .Where(w => w.Id == transaction.WalletId)
                    .FirstOrDefaultAsync();

                if (wallet == null)
                    throw new InvalidOperationException("Wallet not found");

                if (balanceChange < 0 && wallet.Balance + balanceChange < 0)
                    throw new InvalidOperationException("Insufficient funds");

                _context.Transactions.Add(transaction);

                wallet.Balance += balanceChange;
                wallet.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync();
                await dbTransaction.CommitAsync();

                return transaction;
            }
            catch
            {
                await dbTransaction.RollbackAsync();
                throw;
            }
        }, RetryType.Database);
    }

    public async Task<decimal> VerifyBalanceFromTransactionsAsync(Guid walletId)
    {
        var creditTotal = await _context.Transactions
            .AsNoTracking()
            .Where(t => t.WalletId == walletId && t.Type == TransactionType.Credit && t.IsValid)
            .SumAsync(t => t.Amount);

        var debitTotal = await _context.Transactions
            .AsNoTracking()
            .Where(t => t.WalletId == walletId && t.Type == TransactionType.Debit && t.IsValid)
            .SumAsync(t => t.Amount);

        return creditTotal - debitTotal;
    }

    public async Task<Wallet?> GetWalletWithLockAsync(Guid walletId)
    {
        return await _context.Wallets
            .FromSqlRaw("SELECT * FROM \"Wallets\" WHERE \"Id\" = {0} FOR UPDATE", walletId)
            .FirstOrDefaultAsync();
    }

    public async Task<Transaction> CreateTransactionWithExplicitLockAsync(Transaction transaction, decimal balanceChange)
    {
        using var dbTransaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var wallet = await _context.Wallets
                .FromSqlRaw("SELECT * FROM \"Wallets\" WHERE \"Id\" = {0} FOR UPDATE", transaction.WalletId)
                .FirstOrDefaultAsync();

            if (wallet == null)
                throw new InvalidOperationException("Wallet not found");

            if (balanceChange < 0 && wallet.Balance + balanceChange < 0)
                throw new InvalidOperationException("Insufficient funds");

            _context.Transactions.Add(transaction);

            wallet.Balance += balanceChange;
            wallet.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            await dbTransaction.CommitAsync();

            return transaction;
        }
        catch
        {
            await dbTransaction.RollbackAsync();
            throw;
        }
    }

    public async Task<Transaction?> GetTransactionByIdAsync(Guid transactionId)
    {
        return await _context.Transactions
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == transactionId);
    }

    public async Task<Transaction> InvalidateTransactionAsync(Guid transactionId, string reason)
    {
        using var dbTransaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var transaction = await _context.Transactions
                .FirstOrDefaultAsync(t => t.Id == transactionId);

            if (transaction == null)
                throw new InvalidOperationException("Transaction not found");

            if (!transaction.IsValid)
                throw new InvalidOperationException("Transaction is already invalid");

            transaction.IsValid = false;

            var wallet = await _context.Wallets
                .FirstOrDefaultAsync(w => w.Id == transaction.WalletId);

            if (wallet == null)
                throw new InvalidOperationException("Wallet not found");

            var balanceChange = transaction.Type == TransactionType.Credit ? -transaction.Amount : transaction.Amount;
            wallet.Balance += balanceChange;
            wallet.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            await dbTransaction.CommitAsync();

            return transaction;
        }
        catch
        {
            await dbTransaction.RollbackAsync();
            throw;
        }
    }

    public async Task<List<Transaction>> ProcessTransactionBatchAsync(Guid walletId, List<Transaction> transactions)
    {
        return await _retryPolicy.ExecuteAsync(async () =>
        {
            using var dbTransaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var wallet = await _context.Wallets
                    .Where(w => w.Id == walletId)
                    .FirstOrDefaultAsync();

                if (wallet == null)
                    throw new InvalidOperationException("Wallet not found");

                var processedTransactions = new List<Transaction>();
                decimal totalBalanceChange = 0;

                foreach (var transaction in transactions)
                {
                    var balanceChange = transaction.Type == TransactionType.Credit ? transaction.Amount : -transaction.Amount;

                    if (wallet.Balance + totalBalanceChange + balanceChange < 0)
                        throw new InvalidOperationException($"Insufficient funds for transaction batch. Current balance: {wallet.Balance}, Required: {Math.Abs(totalBalanceChange + balanceChange)}");

                    totalBalanceChange += balanceChange;
                    transaction.WalletId = walletId;
                    transaction.Timestamp = DateTime.UtcNow;

                    _context.Transactions.Add(transaction);
                    processedTransactions.Add(transaction);
                }

                wallet.Balance += totalBalanceChange;
                wallet.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync();
                await dbTransaction.CommitAsync();

                return processedTransactions;
            }
            catch (DbUpdateConcurrencyException)
            {
                await dbTransaction.RollbackAsync();
                throw new InvalidOperationException("Concurrent modification detected. Please retry the operation.");
            }
            catch
            {
                await dbTransaction.RollbackAsync();
                throw;
            }
        }, RetryType.Batch);
    }

    public async Task<List<Transaction>> ProcessTransactionBatchWithOptimisticConcurrencyAsync(Guid walletId, List<Transaction> transactions, byte[] expectedRowVersion)
    {
        using var dbTransaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var wallet = await _context.Wallets
                .Where(w => w.Id == walletId)
                .FirstOrDefaultAsync();

            if (wallet == null)
                throw new InvalidOperationException("Wallet not found");

            if (!wallet.RowVersion.SequenceEqual(expectedRowVersion))
                throw new InvalidOperationException("Wallet has been modified by another process. Please refresh and retry.");

            var processedTransactions = new List<Transaction>();
            decimal totalBalanceChange = 0;

            foreach (var transaction in transactions)
            {
                var balanceChange = transaction.Type == TransactionType.Credit ? transaction.Amount : -transaction.Amount;

                if (wallet.Balance + totalBalanceChange + balanceChange < 0)
                    throw new InvalidOperationException($"Insufficient funds for transaction batch. Current balance: {wallet.Balance}, Required: {Math.Abs(totalBalanceChange + balanceChange)}");

                totalBalanceChange += balanceChange;
                transaction.WalletId = walletId;
                transaction.Timestamp = DateTime.UtcNow;

                _context.Transactions.Add(transaction);
                processedTransactions.Add(transaction);
            }

            wallet.Balance += totalBalanceChange;
            wallet.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            await dbTransaction.CommitAsync();

            return processedTransactions;
        }
        catch (DbUpdateConcurrencyException)
        {
            await dbTransaction.RollbackAsync();
            throw new InvalidOperationException("Concurrent modification detected. Please retry the operation.");
        }
        catch
        {
            await dbTransaction.RollbackAsync();
            throw;
        }
    }
}