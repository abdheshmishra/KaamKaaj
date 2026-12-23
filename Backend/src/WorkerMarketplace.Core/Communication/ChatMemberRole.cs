namespace WorkerMarketplace.Core.Communication;

/// <summary>Who someone is in a booking chat.</summary>
public enum ChatMemberRole
{
    Customer,

    /// <summary>The individual worker.</summary>
    Provider,
    CompanyAdmin,

    /// <summary>The company member who has (or had) the job.</summary>
    Member,
}
