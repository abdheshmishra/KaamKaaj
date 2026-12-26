namespace WorkerMarketplace.Core.Communication;

public enum OutboxChannel
{
    Push,
    Sms,
    SignalR,
    Email,
    Internal,
    WhatsApp,
}
