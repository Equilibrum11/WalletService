using System.ComponentModel.DataAnnotations;
using WalletService.Enums;

namespace WalletService.Models;

public class Transaction
{
    [Key]
    public Guid Id { get; set; }

    [Required]
    public Guid WalletId { get; set; }

    [Required]
    public decimal Amount { get; set; }

    [Required]
    public TransactionType Type { get; set; }

    [Required]
    public DateTime Timestamp { get; set; }

    public string Description { get; set; } = string.Empty;

    [Required]
    public bool IsValid { get; set; } = true;

    public virtual Wallet Wallet { get; set; } = null!;
}