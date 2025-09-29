using System.ComponentModel.DataAnnotations;
using WalletService.Enums;

namespace WalletService.DTOs;

public class TransactionRequest
{
    [Required]
    [Range(0.01, double.MaxValue, ErrorMessage = "Amount must be greater than zero")]
    public decimal Amount { get; set; }

    [Required]
    public TransactionType Type { get; set; }

    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;
}