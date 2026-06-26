using System;
using System.Collections.Generic;
using System.Text;

namespace NetworkConfigShared.Models
{
    public class NetworkSettings
    {
        public string AdapterName { get; set; } = "Ethernet";
        public bool EnableDHCP { get; set; } = true;
        public string IPAddress { get; set; } = "";
        public string SubnetMask { get; set; } = "";
        public string DefaultGateway { get; set; } = "";
        public bool ObtainDNSServerAutomatically { get; set; } = true;
        public string DNSServerAddress { get; set; } = "";
        public string AltDNSServerAddress { get; set; } = "";
        public string DHCPIPAddress { get; set; } = "";
        public string DHCPSubnetMask { get; set; } = "";
        public string DHCPDefaultGateway { get; set; } = "";
    }
}
