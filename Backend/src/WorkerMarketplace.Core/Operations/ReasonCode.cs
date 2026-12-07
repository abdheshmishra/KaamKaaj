using WorkerMarketplace.Core.Common;

namespace WorkerMarketplace.Core.Operations;

/// <summary>
/// ops.ReasonCodes — the reasons people pick from when they cancel, decline or report something. The code is a
/// stable ID; the labels are what people read.
/// </summary>
public sealed class ReasonCode : AuditedEntity
{
    public int Id { get; set; }

    /// <summary>Which list the reason belongs to, see <see cref="ReasonLists"/>.</summary>
    public string ListCode { get; set; } = "";
    public string Code { get; set; } = "";
    public string LabelEn { get; set; } = "";

    /// <summary>Empty until an admin adds the Nepali label; the English label is shown meanwhile.</summary>
    public string? LabelNe { get; set; }

    /// <summary>The person must also write a short explanation ("Other" always does).</summary>
    public bool RequiresText { get; set; }

    /// <summary>Admin cancellations only: whether the customer caused it (decides the visit fee).</summary>
    public bool? IsCustomerCaused { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}
