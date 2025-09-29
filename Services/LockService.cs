using WalletService.Interfaces.Services;
using WalletService.Data;
using WalletService.Models;
using WalletService.Models.Configurations;
using WalletService.Enums;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace WalletService.Services;

public class LockService(IConnectionMultiplexer? redis, WalletDbContext dbContext, IRetryPolicyService retryPolicy, IOptions<LockingOptions> lockingOptions, ICircuitBreakerService circuitBreaker) : ILockService
{
    private readonly IDatabase? _redisDatabase = redis?.GetDatabase();
    private readonly WalletDbContext _dbContext = dbContext;
    private readonly IRetryPolicyService _retryPolicy = retryPolicy;
    private readonly LockingOptions _lockingOptions = lockingOptions.Value;
    private readonly string _instanceId = Environment.MachineName + "-" + Guid.NewGuid().ToString("N")[..8];

    public async Task<bool> AcquireLockAsync(string lockKey, TimeSpan expiration, CancellationToken cancellationToken = default)
    {
        var partitionedKey = GetPartitionedKey(lockKey);

        if (_redisDatabase != null && circuitBreaker.IsRedisAvailable)
        {
            try
            {
                var result = await AcquireRedisLockAsync(partitionedKey, expiration);
                circuitBreaker.RecordRedisSuccess();
                return result;
            }
            catch
            {
                circuitBreaker.RecordRedisFailure();
            }
        }

        return await AcquireDatabaseLockAsync(lockKey, cancellationToken);
    }

    public async Task ReleaseLockAsync(string lockKey)
    {
        var partitionedKey = GetPartitionedKey(lockKey);

        if (_redisDatabase != null && circuitBreaker.IsRedisAvailable)
        {
            try
            {
                await ReleaseRedisLockAsync(partitionedKey);
                circuitBreaker.RecordRedisSuccess();
                return;
            }
            catch
            {
                circuitBreaker.RecordRedisFailure();
            }
        }
    }

    private async Task<bool> AcquireRedisLockAsync(string lockKey, TimeSpan expiration)
    {
        var key = $"lock:{lockKey}";
        var value = _instanceId;
        return await _retryPolicy.ExecuteAsync(() =>
            _redisDatabase!.StringSetAsync(key, value, expiration, When.NotExists),
            RetryType.Lock
        );
    }

    private async Task ReleaseRedisLockAsync(string lockKey)
    {
        var key = $"lock:{lockKey}";
        var script = @"
            if redis.call('get', KEYS[1]) == ARGV[1] then
                return redis.call('del', KEYS[1])
            else
                return 0
            end";

        await _retryPolicy.ExecuteAsync(() =>
            _redisDatabase!.ScriptEvaluateAsync(script, new RedisKey[] { key }, new RedisValue[] { _instanceId }),
            RetryType.Lock
        );
    }

    private async Task<bool> AcquireDatabaseLockAsync(string lockKey, CancellationToken cancellationToken = default)
    {
        if (IsWalletLockKey(lockKey))
        {
            var walletId = ExtractWalletId(lockKey);
            try
            {
                var wallet = await _dbContext.Wallets
                    .Where(w => w.Id == walletId)
                    .ExecuteUpdateAsync(w => w.SetProperty(p => p.Balance, p => p.Balance), cancellationToken);

                return wallet > 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        return false;
    }

    private static bool IsWalletLockKey(string lockKey)
    {
        return lockKey.StartsWith("wallet:");
    }

    private static Guid ExtractWalletId(string lockKey)
    {
        var parts = lockKey.Split(':');
        return Guid.Parse(parts[1]);
    }

    private string GetPartitionedKey(string lockKey)
    {
        using var sha1 = SHA1.Create();
        var hash = sha1.ComputeHash(Encoding.UTF8.GetBytes(lockKey));
        var hashValue = BitConverter.ToUInt32(hash, 0);
        var partition = hashValue % _lockingOptions.PartitionCount;
        return $"{lockKey}:p{partition}";
    }
}