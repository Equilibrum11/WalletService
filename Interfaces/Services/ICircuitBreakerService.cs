namespace WalletService.Interfaces.Services;

public interface ICircuitBreakerService
{
    bool IsDatabaseAvailable { get; }
    bool IsRedisAvailable { get; }
    void RecordDatabaseFailure();
    void RecordRedisFailure();
    void RecordDatabaseSuccess();
    void RecordRedisSuccess();
}