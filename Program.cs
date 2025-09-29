using Microsoft.EntityFrameworkCore;
using WalletService.Data;
using WalletService.Repositories;
using WalletService.Services;
using WalletService.Interfaces.Services;
using WalletService.Interfaces.Repositories;
using WalletService.Middleware;
using WalletService.Models;
using WalletService.Models.Configurations;
using StackExchange.Redis;
using Microsoft.Extensions.Options;
using Serilog;
using Serilog.Events;

var builder = WebApplication.CreateBuilder(args);

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .Enrich.WithEnvironmentName()
    .Enrich.WithMachineName()
    .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}")
    .CreateLogger();

builder.Host.UseSerilog();

builder.Services.Configure<RetryPolicyOptions>(
    builder.Configuration.GetSection(RetryPolicyOptions.SectionName));
builder.Services.Configure<CacheOptions>(
    builder.Configuration.GetSection(CacheOptions.SectionName));
builder.Services.Configure<LockingOptions>(
    builder.Configuration.GetSection(LockingOptions.SectionName));
builder.Services.Configure<TransactionOptions>(
    builder.Configuration.GetSection(TransactionOptions.SectionName));
builder.Services.Configure<CircuitBreakerOptions>(
    builder.Configuration.GetSection(CircuitBreakerOptions.SectionName));

builder.Services.AddDbContext<WalletDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

try
{
    var redisConnectionString = builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379";
    var redis = ConnectionMultiplexer.Connect(redisConnectionString);
    builder.Services.AddSingleton<IConnectionMultiplexer>(redis);
}
catch
{
}

builder.Services.AddScoped<ILockService>(provider =>
{
    var redis = provider.GetService<IConnectionMultiplexer>();
    var dbContext = provider.GetRequiredService<WalletDbContext>();
    var retryPolicy = provider.GetRequiredService<IRetryPolicyService>();
    var lockingOptions = provider.GetRequiredService<IOptions<LockingOptions>>();
    var circuitBreaker = provider.GetRequiredService<ICircuitBreakerService>();
    return new LockService(redis, dbContext, retryPolicy, lockingOptions, circuitBreaker);
});

builder.Services.AddMemoryCache();
builder.Services.AddSingleton<ICircuitBreakerService, CircuitBreakerService>();
builder.Services.AddScoped<IRetryPolicyService, RetryPolicyService>();
builder.Services.AddScoped<IWalletRepository, WalletRepository>();
builder.Services.AddScoped<ICacheService>(provider =>
{
    var redis = provider.GetService<IConnectionMultiplexer>();
    var memoryCache = provider.GetRequiredService<Microsoft.Extensions.Caching.Memory.IMemoryCache>();
    var retryPolicy = provider.GetRequiredService<IRetryPolicyService>();
    var cacheOptions = provider.GetRequiredService<IOptions<CacheOptions>>();
    var circuitBreaker = provider.GetRequiredService<ICircuitBreakerService>();
    return new CacheService(redis, memoryCache, retryPolicy, cacheOptions, circuitBreaker);
});
builder.Services.AddScoped<IWalletService>(provider =>
{
    var repository = provider.GetRequiredService<IWalletRepository>();
    var lockService = provider.GetRequiredService<ILockService>();
    var cache = provider.GetRequiredService<ICacheService>();
    var cacheOptions = provider.GetRequiredService<IOptions<CacheOptions>>();
    var lockingOptions = provider.GetRequiredService<IOptions<LockingOptions>>();
    var transactionOptions = provider.GetRequiredService<IOptions<TransactionOptions>>();
    var logger = provider.GetRequiredService<ILogger<WalletService.Services.WalletService>>();
    return new WalletService.Services.WalletService(repository, lockService, cache, cacheOptions, lockingOptions, transactionOptions, logger);
});

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Wallet Service API",
        Version = "v1",
        Description = "Simple wallet service for sports betting platform"
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
    context.Database.EnsureCreated();
}
app.UseMiddleware<RequestCorrelationMiddleware>();
app.UseMiddleware<ExceptionHandlingMiddleware>();

app.UseSwagger();
app.UseSwaggerUI();

app.UseHttpsRedirection();
app.MapControllers();

app.Run();
