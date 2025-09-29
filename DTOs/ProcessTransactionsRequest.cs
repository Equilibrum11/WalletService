using System.ComponentModel.DataAnnotations;

namespace WalletService.DTOs;

public class ProcessTransactionsRequest
{
    [Required]
    [MinLength(1, ErrorMessage = "At least one transaction is required")]
    [MaxLength(50, ErrorMessage = "Maximum 50 transactions per batch")]
    public List<TransactionRequest> Transactions { get; set; } = new();

    public string? RowVersion { get; set; }
}