namespace WalletService.Exceptions;

public class WalletNotFoundException : Exception
{
    public WalletNotFoundException(string userId)
        : base($"Wallet not found for user: {userId}")
    {
    }
}