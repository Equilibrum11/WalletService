using System.ComponentModel.DataAnnotations;

namespace WalletService.DTOs;

public class InvalidateTransactionRequest
{
    [Required]
    [MinLength(1, ErrorMessage = "Reason is required")]
    public string Reason { get; set; } = string.Empty;
}