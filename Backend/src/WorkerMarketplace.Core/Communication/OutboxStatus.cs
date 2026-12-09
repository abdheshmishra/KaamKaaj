namespace WorkerMarketplace.Core.Communication;

public enum OutboxStatus
{
    Pending,
    Processing,
    Sent,
    Failed,
    Dead,
}
