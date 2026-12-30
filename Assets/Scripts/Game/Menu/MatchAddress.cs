using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace DontMess
{
    /// <summary>The address of a match as people write it: "192.168.0.12", or "192.168.0.12:7778" with another port.</summary>
    public static class MatchAddress
    {
        public static bool TryParse(string text, out string address, out ushort port)
        {
            address = "";
            port = Session.DefaultPort;
            string[] parts = (text ?? "").Trim().Split(':');
            if (parts.Length > 2 || !IsAddress(parts[0]))
            {
                return false;
            }

            if (parts.Length == 2
                && (!ushort.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out port) || port == 0))
            {
                port = Session.DefaultPort;
                return false;
            }

            address = parts[0];
            return true;
        }

        public static string Write(string address, ushort port) =>
            port == Session.DefaultPort ? address : address + ":" + port.ToString(CultureInfo.InvariantCulture);

        /// <summary>The address that others in the same network use for this computer, or nothing without a network.</summary>
        public static string OfThisComputer()
        {
            foreach (NetworkInterface card in NetworkInterface.GetAllNetworkInterfaces())
            {
                IPInterfaceProperties properties = card.GetIPProperties();
                // The virtual ones, like those of Docker, don't lead anywhere.
                if (card.OperationalStatus != OperationalStatus.Up || properties.GatewayAddresses.Count == 0)
                {
                    continue;
                }

                foreach (UnicastIPAddressInformation one in properties.UnicastAddresses)
                {
                    if (one.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(one.Address))
                    {
                        return one.Address.ToString();
                    }
                }
            }

            return "";
        }

        // System.Net also accepts "7", which nobody means.
        static bool IsAddress(string text)
        {
            string[] numbers = text.Split('.');
            if (numbers.Length != 4)
            {
                return false;
            }

            foreach (string number in numbers)
            {
                if (!byte.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out _))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
