namespace WorkerMarketplace.Application.Abstractions;

/// <summary>Who is making the current request (null for anonymous requests and background jobs).</summary>
public interface ICurrentUser
{
    /// <summary>Internal user Id, used for the CreatedBy/UpdatedBy columns.</summary>
    long? UserId { get; }

    /// <summary>Active role name (e.g. <c>Admin</c>), for audit entries; null when anonymous.</summary>
    string? Role { get; }
}
