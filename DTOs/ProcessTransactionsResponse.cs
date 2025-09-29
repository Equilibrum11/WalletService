namespace WalletService.DTOs;

public class ProcessTransactionsResponse
{
    public List<TransactionResponse> ProcessedTransactions { get; set; } = new();
    public decimal FinalBalance { get; set; }
    public int SuccessCount { get; set; }
    public int FailedCount { get; set; }
}