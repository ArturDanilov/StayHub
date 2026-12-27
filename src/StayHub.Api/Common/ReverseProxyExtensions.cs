using Microsoft.AspNetCore.HttpOverrides;

namespace StayHub.Api.Common;

public static class ReverseProxyExtensions
{
    private const string TrustedNetworksKey = "ReverseProxy:TrustedNetworks";

    /// <summary>
    /// Restores the client address and scheme sent by a reverse proxy. Without it, every
    /// client behind the proxy shares one address and therefore one login rate limit.
    /// Headers are ignored unless the request comes from a configured network, because
    /// any other caller could forge them.
    /// </summary>
    public static WebApplication UseTrustedReverseProxy(this WebApplication app)
    {
        var trustedNetworks = app.Configuration
            .GetSection(TrustedNetworksKey)
            .Get<string[]>() ?? [];

        if (trustedNetworks.Length == 0)
            return app;

        var options = new ForwardedHeadersOptions
        {
            ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
            ForwardLimit = 1
        };
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();

        foreach (var trustedNetwork in trustedNetworks)
        {
            if (!System.Net.IPNetwork.TryParse(trustedNetwork, out var network))
            {
                throw new InvalidOperationException(
                    $"{TrustedNetworksKey} contains '{trustedNetwork}', which is not a CIDR network.");
            }

            options.KnownIPNetworks.Add(network);
        }

        app.UseForwardedHeaders(options);
        return app;
    }
}
