namespace WorkerMarketplace.Core.Files;

/// <summary>Who may see the file. Restricted = identity documents (verification staff only).</summary>
public enum FileSensitivity
{
    Public,
    Private,
    Restricted,
}
