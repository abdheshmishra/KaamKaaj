namespace WorkerMarketplace.Application.Discovery.Contracts;

/// <summary>The next free times of one provider for a service in a ward.</summary>
public sealed record ProviderFreeSlots(IReadOnlyList<FreeSlot> Items);

public sealed record FreeSlot(DateTime SlotStartUtc, DateTime SlotEndUtc);
