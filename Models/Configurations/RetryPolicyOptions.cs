namespace WalletService.Models.Configurations;

public class RetryPolicyOptions
{
    public const string SectionName = "RetryPolicy";

    public int DatabaseMaxRetries { get; set; } = 1;
    public int DatabaseDelayMs { get; set; } = 100;
    public int RedisMaxRetries { get; set; } = 2;
    public int RedisDelayMs { get; set; } = 25;
    public int LockMaxRetries { get; set; } = 1;
    public int LockDelayMs { get; set; } = 25;
    public int CacheMaxRetries { get; set; } = 2;
    public int CacheDelayMs { get; set; } = 25;
    public int BatchMaxRetries { get; set; } = 1;
    public int BatchDelayMs { get; set; } = 100;
}