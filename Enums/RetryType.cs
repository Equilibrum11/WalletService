namespace WalletService.Enums;

public enum RetryType
{
    Database,
    Redis,
    Lock,
    Cache,
    Batch
}