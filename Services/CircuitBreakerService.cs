using WalletService.Interfaces.Services;
using WalletService.Models.Configurations;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace WalletService.Services;

public class CircuitBreakerService(IOptions<CircuitBreakerOptions> options, IConnectionMultiplexer? redis) : ICircuitBreakerService
{
    private readonly CircuitBreakerOptions _options = options.Value;
    private readonly IDatabase? _redisDatabase = redis?.GetDatabase();
    private const string DB_FAILURES_KEY = "circuit_breaker:db_failures";
    private const string REDIS_FAILURES_KEY = "circuit_breaker:redis_failures";
    private const string DB_LAST_FAILURE_KEY = "circuit_breaker:db_last_failure";
    private const string REDIS_LAST_FAILURE_KEY = "circuit_breaker:redis_last_failure";

    public bool IsDatabaseAvailable
    {
        get
        {
            var failures = GetFailureCount(DB_FAILURES_KEY);
            if (failures < _options.DatabaseFailureThreshold) return true;

            var lastFailure = GetLastFailureTime(DB_LAST_FAILURE_KEY);
            if (DateTime.UtcNow - lastFailure > TimeSpan.FromSeconds(_options.RecoveryTimeSeconds))
            {
                ResetFailures(DB_FAILURES_KEY);
                return true;
            }
            return false;
        }
    }

    public bool IsRedisAvailable
    {
        get
        {
            if (_redisDatabase == null) return false;

            var failures = GetFailureCount(REDIS_FAILURES_KEY);
            if (failures < _options.RedisFailureThreshold) return true;

            var lastFailure = GetLastFailureTime(REDIS_LAST_FAILURE_KEY);
            if (DateTime.UtcNow - lastFailure > TimeSpan.FromSeconds(_options.RecoveryTimeSeconds))
            {
                ResetFailures(REDIS_FAILURES_KEY);
                return true;
            }
            return false;
        }
    }

    public void RecordDatabaseFailure()
    {
        IncrementFailures(DB_FAILURES_KEY);
        SetLastFailureTime(DB_LAST_FAILURE_KEY);
    }

    public void RecordRedisFailure()
    {
        IncrementFailures(REDIS_FAILURES_KEY);
        SetLastFailureTime(REDIS_LAST_FAILURE_KEY);
    }

    public void RecordDatabaseSuccess()
    {
        DecrementFailures(DB_FAILURES_KEY);
    }

    public void RecordRedisSuccess()
    {
        DecrementFailures(REDIS_FAILURES_KEY);
    }

    private int GetFailureCount(string key)
    {
        try
        {
            if (_redisDatabase != null && _redisDatabase.Multiplexer.IsConnected)
            {
                var value = _redisDatabase.StringGet(key);
                return value.HasValue ? (int)value : 0;
            }
        }
        catch { }
        return 0;
    }

    private DateTime GetLastFailureTime(string key)
    {
        try
        {
            if (_redisDatabase != null && _redisDatabase.Multiplexer.IsConnected)
            {
                var value = _redisDatabase.StringGet(key);
                return value.HasValue ? DateTime.FromBinary((long)value) : DateTime.MinValue;
            }
        }
        catch { }
        return DateTime.MinValue;
    }

    private void IncrementFailures(string key)
    {
        try
        {
            _redisDatabase?.StringIncrement(key);
            _redisDatabase?.KeyExpire(key, TimeSpan.FromHours(1));
        }
        catch { }
    }

    private void DecrementFailures(string key)
    {
        try
        {
            if (_redisDatabase != null && _redisDatabase.Multiplexer.IsConnected)
            {
                var current = _redisDatabase.StringGet(key);
                if (current.HasValue && (int)current > 0)
                {
                    _redisDatabase.StringDecrement(key);
                }
            }
        }
        catch { }
    }

    private void SetLastFailureTime(string key)
    {
        try
        {
            _redisDatabase?.StringSet(key, DateTime.UtcNow.ToBinary(), TimeSpan.FromHours(1));
        }
        catch { }
    }

    private void ResetFailures(string key)
    {
        try
        {
            _redisDatabase?.KeyDelete(key);
        }
        catch { }
    }
}