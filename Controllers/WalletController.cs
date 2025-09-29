using Microsoft.AspNetCore.Mvc;
using WalletService.DTOs;
using WalletService.Interfaces.Services;
using WalletService.Enums;

namespace WalletService.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class WalletController : BaseController
{
    private readonly IWalletService _walletService;

    public WalletController(IWalletService walletService)
    {
        _walletService = walletService;
    }

    [HttpPost]
    public async Task<IActionResult> CreateWallet([FromBody] CreateWalletRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest("Invalid request data");

        var wallet = await _walletService.CreateWalletAsync(request.UserId);

        var response = new WalletResponse
        {
            Id = wallet.Id,
            UserId = wallet.UserId,
            Balance = wallet.Balance,
            CreatedAt = wallet.CreatedAt,
            RowVersion = Convert.ToBase64String(wallet.RowVersion)
        };

        return Created(response);
    }

    [HttpGet("{userId}")]
    public async Task<IActionResult> GetWallet(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return BadRequest("UserId is required");

        var wallet = await _walletService.GetWalletAsync(userId);
        if (wallet == null)
            return NotFound("Wallet not found");

        var response = new WalletResponse
        {
            Id = wallet.Id,
            UserId = wallet.UserId,
            Balance = wallet.Balance,
            CreatedAt = wallet.CreatedAt,
            RowVersion = Convert.ToBase64String(wallet.RowVersion)
        };

        return Ok(response);
    }

    [HttpPost("{userId}/credit")]
    public async Task<IActionResult> CreditFunds(string userId, [FromBody] CreditFundsRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest("Invalid request data");

        var transactionRequests = new List<TransactionRequest>
        {
            new TransactionRequest
            {
                Amount = request.Amount,
                Type = TransactionType.Credit,
                Description = request.Description
            }
        };

        var transactions = await _walletService.ProcessTransactionsAsync(userId, transactionRequests);
        var transaction = transactions.First();

        var response = new TransactionResponse
        {
            Id = transaction.Id,
            WalletId = transaction.WalletId,
            Amount = transaction.Amount,
            Type = transaction.Type,
            Description = transaction.Description,
            Timestamp = transaction.Timestamp,
            IsValid = transaction.IsValid
        };

        return Ok(response);
    }

    [HttpPost("{userId}/debit")]
    public async Task<IActionResult> DebitFunds(string userId, [FromBody] DebitFundsRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest("Invalid request data");

        var transactionRequests = new List<TransactionRequest>
        {
            new TransactionRequest
            {
                Amount = request.Amount,
                Type = TransactionType.Debit,
                Description = request.Description
            }
        };

        var transactions = await _walletService.ProcessTransactionsAsync(userId, transactionRequests);
        var transaction = transactions.First();

        var response = new TransactionResponse
        {
            Id = transaction.Id,
            WalletId = transaction.WalletId,
            Amount = transaction.Amount,
            Type = transaction.Type,
            Description = transaction.Description,
            Timestamp = transaction.Timestamp,
            IsValid = transaction.IsValid
        };

        return Ok(response);
    }

    [HttpPost("{userId}/process-transactions")]
    public async Task<IActionResult> ProcessTransactions(string userId, [FromBody] ProcessTransactionsRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest("Invalid request data");

        if (string.IsNullOrWhiteSpace(userId))
            return BadRequest("UserId is required");

        var processedTransactions = !string.IsNullOrEmpty(request.RowVersion)
            ? await _walletService.ProcessTransactionsWithOptimisticConcurrencyAsync(userId, request.Transactions, Convert.FromBase64String(request.RowVersion))
            : await _walletService.ProcessTransactionsAsync(userId, request.Transactions);
        var finalBalance = await _walletService.GetWalletBalanceAsync(userId);

        var response = new ProcessTransactionsResponse
        {
            ProcessedTransactions = processedTransactions.Select(t => new TransactionResponse
            {
                Id = t.Id,
                WalletId = t.WalletId,
                Amount = t.Amount,
                Type = t.Type,
                Description = t.Description,
                Timestamp = t.Timestamp,
                IsValid = t.IsValid
            }).ToList(),
            FinalBalance = finalBalance,
            SuccessCount = processedTransactions.Count,
            FailedCount = 0
        };

        return Ok(response);
    }

    [HttpPost("transactions/{transactionId}/invalidate")]
    public async Task<IActionResult> InvalidateTransaction(Guid transactionId, [FromBody] InvalidateTransactionRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest("Invalid request data");

        var transaction = await _walletService.InvalidateTransactionAsync(transactionId, request.Reason);
        var response = new TransactionResponse
        {
            Id = transaction.Id,
            WalletId = transaction.WalletId,
            Amount = transaction.Amount,
            Type = transaction.Type,
            Description = transaction.Description,
            Timestamp = transaction.Timestamp,
            IsValid = transaction.IsValid
        };

        return Ok(response);
    }
}