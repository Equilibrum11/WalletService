using WalletService.Models;

namespace WalletService.Interfaces.Repositories;

public interface IWalletRepository
{
    Task<Wallet?> GetWalletByUserIdAsync(string userId);
    Task<Wallet> CreateWalletAsync(string userId);
    Task<Transaction> CreateTransactionAsync(Transaction transaction);
    Task<bool> WalletExistsAsync(string userId);
    Task<decimal> ComputeWalletBalanceAsync(Guid walletId);
    Task<Transaction> CreateTransactionAndUpdateBalanceAsync(Transaction transaction, decimal balanceChange);
    Task<decimal> VerifyBalanceFromTransactionsAsync(Guid walletId);
    Task<Transaction?> GetTransactionByIdAsync(Guid transactionId);
    Task<Transaction> InvalidateTransactionAsync(Guid transactionId, string reason);
    Task<List<Transaction>> ProcessTransactionBatchAsync(Guid walletId, List<Transaction> transactions);
    Task<List<Transaction>> ProcessTransactionBatchWithOptimisticConcurrencyAsync(Guid walletId, List<Transaction> transactions, byte[] expectedRowVersion);
}