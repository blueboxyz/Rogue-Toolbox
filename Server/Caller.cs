using System.Net;
using System.Net.Sockets;

namespace RogueToolbox.Server;

/// <summary>Whom a request is counted against.</summary>
public static class Caller
{
    /// <summary>
    /// Behind the tunnel everyone comes from this machine; Cloudflare says who it really was. One IPv6 user has
    /// a whole block of addresses, so those are counted by the block.
    /// </summary>
    public static string Of(string? cloudflareSays, IPAddress? connection)
    {
        if (!IPAddress.TryParse(cloudflareSays, out var address)) address = connection;
        if (address is null) return "";
        if (address.AddressFamily != AddressFamily.InterNetworkV6 || address.IsIPv4MappedToIPv6) return address.ToString();
        return Convert.ToHexString(address.GetAddressBytes(), 0, 8);
    }
}
