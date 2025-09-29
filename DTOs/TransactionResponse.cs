using WalletService.Enums;

namespace WalletService.DTOs;

public class TransactionResponse
{
    public Guid Id { get; init; }

    public Guid WalletId { get; init; }

    public decimal Amount { get; init; }

    public TransactionType Type { get; init; }

    public DateTime Timestamp { get; init; }

    public string Description { get; init; } = string.Empty;

    public bool IsValid { get; init; } = true;
}