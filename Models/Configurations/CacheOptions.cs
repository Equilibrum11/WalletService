namespace WalletService.Models.Configurations;

public class CacheOptions
{
    public const string SectionName = "Cache";

    public int BalanceExpiryMinutes { get; set; } = 2;
    public int WalletExpiryMinutes { get; set; } = 10;
    public int MemoryExpiryMinutes { get; set; } = 1;
    public int MemoryCacheSizeLimit { get; set; } = 1000;
    public bool EnableDistributedCache { get; set; } = true;
}