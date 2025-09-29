namespace WalletService.Models.Configurations;

public class LockingOptions
{
    public const string SectionName = "Locking";

    public int PartitionCount { get; set; } = 100;
    public int DefaultTimeoutSeconds { get; set; } = 30;
}