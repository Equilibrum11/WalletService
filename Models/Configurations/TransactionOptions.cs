namespace WalletService.Models.Configurations;

public class TransactionOptions
{
    public const string SectionName = "Transaction";

    public int MaxBatchSize { get; set; } = 50;
}