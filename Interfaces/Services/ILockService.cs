namespace WalletService.Interfaces.Services;

public interface ILockService
{
    Task<bool> AcquireLockAsync(string lockKey, TimeSpan expiration, CancellationToken cancellationToken = default);
    Task ReleaseLockAsync(string lockKey);
}