using WalletService.Enums;

namespace WalletService.Interfaces.Services;

public interface IRetryPolicyService
{
    Task<T> ExecuteAsync<T>(Func<Task<T>> operation, RetryType retryType, Func<Exception, bool>? shouldRetry = null);
    Task ExecuteAsync(Func<Task> operation, RetryType retryType, Func<Exception, bool>? shouldRetry = null);
}