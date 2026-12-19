using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace vmsOpenAcars.Services.MobileProxy
{
    /// <summary>
    /// Direcciones locales y filtro de LAN. El proxy escucha en una interfaz concreta y además
    /// rechaza cualquier cliente que no venga de una dirección privada/enlace local/loopback:
    /// no se abre ningún puerto en el router y una red pública no debe poder alcanzarlo.
    /// </summary>
    internal static class MobileProxyNetwork
    {
        internal static IPAddress ResolveBindAddress(string configured)
        {
            IPAddress parsed;
            if (!string.IsNullOrWhiteSpace(configured) &&
                IPAddress.TryParse(configured.Trim(), out parsed))
                return parsed;

            return PreferredLocalAddress() ?? IPAddress.Loopback;
        }

        /// <summary>
        /// La IPv4 local no-loopback preferida (la que se pone en la URL del QR). Se prefieren las
        /// privadas **enrutables** (10/8, 172.16/12, 192.168/16) sobre las de enlace local
        /// (169.254/16): una interfaz sin DHCP puede estar «Up» con una 169.254 y Windows puede
        /// rechazar el bind con acceso denegado o dirección no válida, mientras la LAN real sí
        /// sirve el móvil.
        /// </summary>
        internal static IPAddress PreferredLocalAddress()
        {
            IList<IPAddress> candidates = LocalIPv4Addresses();
            foreach (IPAddress address in candidates)
            {
                if (IsRoutablePrivate(address)) return address;
            }
            foreach (IPAddress address in candidates)
            {
                if (IsPrivate(address)) return address;
            }
            foreach (IPAddress address in candidates)
                return address;
            return null;
        }

        private static bool IsRoutablePrivate(IPAddress address)
        {
            if (address == null || address.AddressFamily != AddressFamily.InterNetwork) return false;
            byte[] b = address.GetAddressBytes();
            return b[0] == 10
                || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                || (b[0] == 192 && b[1] == 168);
        }

        internal static IList<IPAddress> LocalIPv4Addresses()
        {
            var result = new List<IPAddress>();
            try
            {
                foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                    foreach (UnicastIPAddressInformation info in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (info.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        if (IPAddress.IsLoopback(info.Address)) continue;
                        if (!result.Contains(info.Address)) result.Add(info.Address);
                    }
                }
            }
            catch { /* sin interfaces: se cae al loopback y el proxy no sale a la LAN */ }
            return result;
        }

        internal static bool IsLanClient(IPAddress address)
        {
            if (address == null) return false;
            if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();

            if (IPAddress.IsLoopback(address)) return true;

            if (address.AddressFamily == AddressFamily.InterNetwork)
            {
                byte[] b = address.GetAddressBytes();
                if (b[0] == 10) return true;
                if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return true;
                if (b[0] == 192 && b[1] == 168) return true;
                if (b[0] == 169 && b[1] == 254) return true; // enlace local / hotspot sin DHCP
                return false;
            }

            if (address.AddressFamily == AddressFamily.InterNetworkV6)
            {
                if (address.IsIPv6LinkLocal) return true;
                byte[] b = address.GetAddressBytes();
                // fc00::/7 (unique local) — el equivalente IPv6 de una LAN privada.
                return (b[0] & 0xFE) == 0xFC;
            }

            return false;
        }

        private static bool IsPrivate(IPAddress address)
        {
            if (address.AddressFamily != AddressFamily.InterNetwork) return false;
            byte[] b = address.GetAddressBytes();
            return b[0] == 10
                || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                || (b[0] == 192 && b[1] == 168)
                || (b[0] == 169 && b[1] == 254);
        }

        internal static string UrlFor(IPAddress address, int port)
        {
            string host = address.AddressFamily == AddressFamily.InterNetworkV6
                ? "[" + address + "]"
                : address.ToString();
            return "https://" + host + ":" + port;
        }
    }
}
