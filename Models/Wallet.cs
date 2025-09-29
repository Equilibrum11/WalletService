using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace WalletService.Models;

public class Wallet
{
    [Key]
    public Guid Id { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;

    [Required]
    public decimal Balance { get; set; } = 0m;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = new byte[8];

    public virtual ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();
}