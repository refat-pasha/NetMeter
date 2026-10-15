namespace NetMeter.Core.Models;

/// <summary>The kind of network a connection physically is.</summary>
public enum NetworkInterfaceKind
{
    /// <summary>Wired Ethernet.</summary>
    Ethernet,

    /// <summary>Wi-Fi.</summary>
    Wireless,

    /// <summary>Cellular / mobile broadband.</summary>
    Cellular,

    /// <summary>Point-to-point or VPN tunnel.</summary>
    Tunnel,

    /// <summary>Dial-up or PPPoE connection.</summary>
    Ppp,

    /// <summary>Software loopback, which carries no internet traffic.</summary>
    Loopback,

    /// <summary>Anything the shell could not classify.</summary>
    Other,
}
