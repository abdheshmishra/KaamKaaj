namespace WorkerMarketplace.Core.Files;

/// <summary>Virus scan result. Only clean files can be viewed.</summary>
public enum FileScanStatus
{
    Pending,
    Clean,
    Rejected,
}
