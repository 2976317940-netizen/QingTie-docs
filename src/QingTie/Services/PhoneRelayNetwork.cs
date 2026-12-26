using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace QingTie.Services;

public static class PhoneRelayNetwork
{
    /// <summary>
    /// Returns candidate LAN IPv4 addresses in the order most likely to be
    /// reachable from the phone (Wi-Fi / Ethernet, 192.168.x.x first).
    /// </summary>
    public static IReadOnlyList<string> GetLocalIPv4Addresses()
    {
        var candidates = new List<(string Address, int Score)>();
        NetworkInterface[] interfaces;
        try
        {
            interfaces = NetworkInterface.GetAllNetworkInterfaces();
        }
        catch (NetworkInformationException)
        {
            return Array.Empty<string>();
        }

        foreach (var networkInterface in interfaces)
        {
            try
            {
                if (networkInterface.OperationalStatus != OperationalStatus.Up ||
                    networkInterface.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                {
                    continue;
                }

                var properties = networkInterface.GetIPProperties();
                var description = (networkInterface.Name + " " + networkInterface.Description).ToLowerInvariant();
                var looksVirtual = description.Contains("vethernet") ||
                                   description.Contains("wsl") ||
                                   description.Contains("hyper-v") ||
                                   description.Contains("vmware") ||
                                   description.Contains("virtualbox") ||
                                   description.Contains("tailscale") ||
                                   description.Contains("zerotier") ||
                                   description.Contains("wireguard") ||
                                   description.Contains("clash") ||
                                   description.Contains("mihomo");

                foreach (var unicast in properties.UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily != AddressFamily.InterNetwork)
                    {
                        continue;
                    }

                    var address = unicast.Address.ToString();
                    if (IPAddress.IsLoopback(unicast.Address) ||
                        address.StartsWith("169.254.", StringComparison.Ordinal) ||
                        address.StartsWith("0.", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var score = 0;
                    if (looksVirtual)
                    {
                        score += 1000;
                    }

                    if (address.StartsWith("192.168.", StringComparison.Ordinal))
                    {
                        score -= 120;
                    }
                    else if (address.StartsWith("10.", StringComparison.Ordinal))
                    {
                        score -= 50;
                    }
                    else if (IsPrivate172(unicast.Address))
                    {
                        score -= 40;
                    }

                    if (networkInterface.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                    {
                        score -= 30;
                    }
                    else if (networkInterface.NetworkInterfaceType == NetworkInterfaceType.Ethernet)
                    {
                        score -= 20;
                    }

                    candidates.Add((address, score));
                }
            }
            catch (NetworkInformationException)
            {
            }
        }

        return candidates
            .OrderBy(item => item.Score)
            .Select(item => item.Address)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    private static bool IsPrivate172(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        return bytes.Length == 4 && bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31;
    }
}
