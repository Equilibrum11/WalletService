namespace WalletService.Models.Configurations;

public class CircuitBreakerOptions
{
    public const string SectionName = "CircuitBreaker";

    public int DatabaseFailureThreshold { get; set; } = 3;
    public int RedisFailureThreshold { get; set; } = 5;
    public int RecoveryTimeSeconds { get; set; } = 30;
}