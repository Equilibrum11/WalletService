using WalletService.Models;
using WalletService.DTOs;

namespace WalletService.Interfaces.Services;

public interface IWalletService
{
    Task<Wallet> CreateWalletAsync(string userId);
    Task<Wallet?> GetWalletAsync(string userId);
    Task<decimal> GetWalletBalanceAsync(string userId);
    Task<List<Transaction>> ProcessTransactionsAsync(string userId, List<TransactionRequest> transactions);
    Task<Transaction> InvalidateTransactionAsync(Guid transactionId, string reason);
    Task<List<Transaction>> ProcessTransactionsWithOptimisticConcurrencyAsync(string userId, List<TransactionRequest> transactions, byte[] expectedRowVersion);
}