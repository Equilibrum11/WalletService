namespace WalletService.Exceptions;

public class InsufficientBalanceException : Exception
{
    public InsufficientBalanceException(decimal currentBalance, decimal requestedAmount)
        : base($"Insufficient balance. Current: {currentBalance}, Requested: {requestedAmount}")
    {
    }
}