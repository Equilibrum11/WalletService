using System.ComponentModel.DataAnnotations;

namespace WalletService.DTOs;

public class CreateWalletRequest
{
    [Required]
    [StringLength(100, MinimumLength = 1)]
    public string UserId { get; init; } = string.Empty;
}