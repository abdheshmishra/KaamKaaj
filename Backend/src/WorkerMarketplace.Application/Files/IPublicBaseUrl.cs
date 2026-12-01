namespace WorkerMarketplace.Application.Files;

/// <summary>The API's public address (e.g. https://api.example.com), used to build file links.</summary>
public interface IPublicBaseUrl
{
    string BaseUrl { get; }
}
