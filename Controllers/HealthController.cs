using Microsoft.AspNetCore.Mvc;
using WalletService.Interfaces.Services;
using StackExchange.Redis;

namespace WalletService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
    private readonly IConnectionMultiplexer? _redis;
    private readonly ICircuitBreakerService _circuitBreaker;

    public HealthController(IConnectionMultiplexer? redis, ICircuitBreakerService circuitBreaker)
    {
        _redis = redis;
        _circuitBreaker = circuitBreaker;
    }

    [HttpGet]
    public IActionResult GetHealth()
    {
        var health = new
        {
            Status = "Healthy",
            Timestamp = DateTime.UtcNow,
            Services = new
            {
                Database = _circuitBreaker.IsDatabaseAvailable ? "Healthy" : "Unhealthy",
                Redis = _circuitBreaker.IsRedisAvailable ? "Healthy" : "Unhealthy"
            }
        };

        var isHealthy = _circuitBreaker.IsDatabaseAvailable;
        return isHealthy ? Ok(health) : StatusCode(503, health);
    }

    [HttpGet("ready")]
    public IActionResult GetReadiness()
    {
        var ready = new
        {
            Status = "Ready",
            Timestamp = DateTime.UtcNow
        };

        return Ok(ready);
    }

    [HttpGet("live")]
    public IActionResult GetLiveness()
    {
        var live = new
        {
            Status = "Alive",
            Timestamp = DateTime.UtcNow
        };

        return Ok(live);
    }
}