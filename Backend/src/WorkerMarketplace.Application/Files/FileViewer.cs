namespace WorkerMarketplace.Application.Files;

/// <summary>Who is asking for a file link: signed-in user (or not) and their current staff permissions.</summary>
public sealed record FileViewer(long? UserId, string? Role, IReadOnlyCollection<string> StaffPermissions);
