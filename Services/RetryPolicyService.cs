using Microsoft.Extensions.Options;
using WalletService.Models.Configurations;
using WalletService.Enums;
using WalletService.Interfaces.Services;

namespace WalletService.Services;

public class RetryPolicyService : IRetryPolicyService
{
    private readonly RetryPolicyOptions _options;

    public RetryPolicyService(IOptions<RetryPolicyOptions> options)
    {
        _options = options.Value;
    }

    public async Task<T> ExecuteAsync<T>(
        Func<Task<T>> operation,
        RetryType retryType,
        Func<Exception, bool>? shouldRetry = null)
    {
        var (maxRetries, delayMs) = GetRetrySettings(retryType);
        var attempt = 0;

        while (true)
        {
            try
            {
                return await operation();
            }
            catch (Exception ex) when (attempt < maxRetries && (shouldRetry?.Invoke(ex) ?? IsRetriableException(ex)))
            {
                attempt++;
                if (attempt < maxRetries)
                {
                    await Task.Delay(delayMs * attempt);
                }
                else
                {
                    throw;
                }
            }
        }
    }

    public async Task ExecuteAsync(
        Func<Task> operation,
        RetryType retryType,
        Func<Exception, bool>? shouldRetry = null)
    {
        await ExecuteAsync(async () =>
        {
            await operation();
            return true;
        }, retryType, shouldRetry);
    }

    private (int maxRetries, int delayMs) GetRetrySettings(RetryType retryType)
    {
        return retryType switch
        {
            RetryType.Database => (_options.DatabaseMaxRetries, _options.DatabaseDelayMs),
            RetryType.Redis => (_options.RedisMaxRetries, _options.RedisDelayMs),
            RetryType.Lock => (_options.LockMaxRetries, _options.LockDelayMs),
            RetryType.Cache => (_options.CacheMaxRetries, _options.CacheDelayMs),
            RetryType.Batch => (_options.BatchMaxRetries, _options.BatchDelayMs),
            _ => (1, 50)
        };
    }

    private static bool IsRetriableException(Exception ex)
    {
        if (ex is Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException)
            return false;

        if (ex is Microsoft.EntityFrameworkCore.DbUpdateException && ex.InnerException?.Message.Contains("timeout") == true)
            return true;

        if (ex is TimeoutException || ex is System.Net.Sockets.SocketException)
            return true;

        var exceptionType = ex.GetType().FullName;
        if (exceptionType == "StackExchange.Redis.RedisTimeoutException" ||
            exceptionType == "StackExchange.Redis.RedisConnectionException")
            return true;

        return false;
    }
}