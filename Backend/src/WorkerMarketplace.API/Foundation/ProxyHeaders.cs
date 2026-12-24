using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace WorkerMarketplace.API.Foundation;

/// <summary>
/// The real caller's address and scheme when the API sits behind a reverse proxy (D-126). Without this, every caller
/// looks like the proxy: per-address limits are shared by everyone and audit rows record the proxy's address.
/// <c>X-Forwarded-For</c> / <c>X-Forwarded-Proto</c> are believed only from the proxies named in
/// <c>Network:KnownProxies</c> (addresses) or <c>Network:KnownNetworks</c> (CIDR, e.g. 10.0.0.0/8), plus this machine
/// itself. From anyone else the headers are ignored, so a caller can't pretend to be someone else.
/// </summary>
internal static class ProxyHeaders
{
    public static IServiceCollection AddProxyHeaders(this IServiceCollection services)
    {
        services.AddOptions<ForwardedHeadersOptions>().Configure<IConfiguration>((options, configuration) =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            options.ForwardLimit = 1; // only the nearest proxy's word counts
            foreach (var address in configuration.GetSection("Network:KnownProxies").Get<string[]>() ?? [])
            {
                options.KnownProxies.Add(IPAddress.Parse(address));
            }

            foreach (var network in configuration.GetSection("Network:KnownNetworks").Get<string[]>() ?? [])
            {
                options.KnownNetworks.Add(Microsoft.AspNetCore.HttpOverrides.IPNetwork.Parse(network));
            }
        });
        return services;
    }
}
