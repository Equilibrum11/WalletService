using StackExchange.Redis;
using System.Text.Json;
using WalletService.Interfaces.Services;
using WalletService.Models;
using WalletService.Models.Configurations;
using WalletService.Enums;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace WalletService.Services;

public class CacheService(IConnectionMultiplexer? redis, IMemoryCache memoryCache, IRetryPolicyService retryPolicy, IOptions<CacheOptions> cacheOptions, ICircuitBreakerService circuitBreaker) : ICacheService
{
    private readonly IDatabase? _database = redis?.GetDatabase();
    private readonly CacheOptions _cacheOptions = cacheOptions.Value;

    public async Task<T?> GetAsync<T>(string key)
    {
        if (memoryCache.TryGetValue(key, out T? memoryValue))
            return memoryValue;

        if (_database != null && circuitBreaker.IsRedisAvailable)
        {
            try
            {
                var value = await retryPolicy.ExecuteAsync(() =>
                    _database.StringGetAsync(key),
                    RetryType.Cache
                );

                if (value.HasValue)
                {
                    var redisValue = JsonSerializer.Deserialize<T>(value!);
                    memoryCache.Set(key, redisValue, TimeSpan.FromMinutes(_cacheOptions.MemoryExpiryMinutes));
                    circuitBreaker.RecordRedisSuccess();
                    return redisValue;
                }
            }
            catch
            {
                circuitBreaker.RecordRedisFailure();
            }
        }

        return default;
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? expiry = null)
    {
        memoryCache.Set(key, value, TimeSpan.FromMinutes(_cacheOptions.MemoryExpiryMinutes));

        if (_database != null && circuitBreaker.IsRedisAvailable)
        {
            try
            {
                var json = JsonSerializer.Serialize(value);
                var exp = expiry ?? GetSmartTTL(key);

                await retryPolicy.ExecuteAsync(() =>
                    _database.StringSetAsync(key, json, exp),
                    RetryType.Cache
                );
                circuitBreaker.RecordRedisSuccess();
            }
            catch
            {
                circuitBreaker.RecordRedisFailure();
            }
        }
    }

    private TimeSpan GetSmartTTL(string key)
    {
        return key switch
        {
            var k when k.StartsWith("balance:") => TimeSpan.FromMinutes(_cacheOptions.BalanceExpiryMinutes),
            var k when k.StartsWith("wallet:") => TimeSpan.FromMinutes(_cacheOptions.WalletExpiryMinutes),
            _ => TimeSpan.FromMinutes(_cacheOptions.WalletExpiryMinutes)
        };
    }

    public async Task RemoveAsync(string key)
    {
        memoryCache.Remove(key);

        if (_database != null && circuitBreaker.IsRedisAvailable)
        {
            try
            {
                await retryPolicy.ExecuteAsync(() =>
                    _database.KeyDeleteAsync(key),
                    RetryType.Cache
                );
                circuitBreaker.RecordRedisSuccess();
            }
            catch
            {
                circuitBreaker.RecordRedisFailure();
            }
        }
    }

    public async Task InvalidateWalletCacheAsync(string userId)
    {
        var walletKey = $"wallet:{userId}";
        var balanceKey = $"balance:{userId}";

        memoryCache.Remove(walletKey);
        memoryCache.Remove(balanceKey);

        if (_database != null && circuitBreaker.IsRedisAvailable)
        {
            try
            {
                var keys = new RedisKey[] { walletKey, balanceKey };
                await retryPolicy.ExecuteAsync(() =>
                    _database.KeyDeleteAsync(keys),
                    RetryType.Cache
                );
                circuitBreaker.RecordRedisSuccess();
            }
            catch
            {
                circuitBreaker.RecordRedisFailure();
            }
        }
    }
}