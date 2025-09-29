namespace WalletService.Exceptions;

public class LockAcquisitionException : Exception
{
    public LockAcquisitionException(string lockKey)
        : base($"Failed to acquire lock for: {lockKey}")
    {
    }
}