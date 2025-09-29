namespace WalletService.Exceptions;

public class InvalidTransactionAmountException : Exception
{
    public InvalidTransactionAmountException(decimal amount)
        : base($"Invalid transaction amount: {amount}")
    {
    }
}