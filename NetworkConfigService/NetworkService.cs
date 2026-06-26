using Microsoft.Win32;
using NetworkConfigShared.Models;
using System;
using System.Collections.Generic;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.Versioning;
using System.Text;

namespace NetworkConfigService
{
    [SupportedOSPlatform("windows")]
    public class NetworkService
    {
        private readonly ILogger<NetworkService> _logger;

        private static readonly Dictionary<uint, string> ReturnCodes = new()
        {
            { 0,   "Successful completion, no reboot required" },
            { 1,   "Successful completion, reboot required" },
            { 64,  "Method not supported on this platform" },
            { 65,  "Unknown failure" },
            { 66,  "Invalid subnet mask" },
            { 67,  "An error occurred while processing an instance that was returned" },
            { 68,  "Invalid input parameter" },
            { 69,  "More than 5 gateways specified" },
            { 70,  "Invalid IP address" },
            { 71,  "Invalid gateway IP address" },
            { 72,  "An error occurred while accessing the Registry for the requested information" },
            { 73,  "Invalid domain name" },
            { 74,  "Invalid host name" },
            { 75,  "No primary or secondary WINS server defined" },
            { 76,  "Invalid file" },
            { 77,  "Invalid system path" },
            { 78,  "File copy failed" },
            { 79,  "Invalid security parameter" },
            { 80,  "Unable to configure TCP/IP service" },
            { 81,  "Unable to configure DHCP service" },
            { 82,  "Unable to renew DHCP lease" },
            { 83,  "Unable to release DHCP lease" },
            { 84,  "IP not enabled on adapter" },
            { 85,  "IPX not enabled on adapter" },
            { 86,  "Frame or network number bounds error" },
            { 87,  "Invalid frame type" },
            { 88,  "Invalid network number" },
            { 89,  "Duplicate network number" },
            { 90,  "Parameter out of bounds" },
            { 91,  "Access denied" },
            { 92,  "Out of memory" },
            { 93,  "Already exists" },
            { 94,  "Path, file, or object not found" },
            { 95,  "Unable to notify service" },
            { 96,  "Unable to notify DNS service" },
            { 97,  "Interface not configurable" },
            { 98,  "Not all DHCP leases could be released or renewed" },
            { 100, "DHCP not enabled on adapter" },
        };
        public NetworkService(ILogger<NetworkService> logger)
        {
            _logger = logger;
        }

        public List<string> GetAdapterNames()
        {
            return NetworkInterface.GetAllNetworkInterfaces().Where(n => n.NetworkInterfaceType != NetworkInterfaceType.Loopback).Select(n => n.Name).ToList();
        }

        public NetworkSettings GetCurrentSettings(string adapterName)
        {
            var settings = new NetworkSettings { AdapterName = adapterName };
            string adapterId = GetAdapterId(adapterName);

            if (string.IsNullOrEmpty(adapterId))
            {
                _logger.LogWarning($"Adapter {adapterName} not found.");
            }

            using var managementClass = new ManagementClass("Win32_NetworkAdapterConfiguration");
            foreach (ManagementObject obj in managementClass.GetInstances())
            {
                if (obj["SettingsId"]?.ToString() != adapterId)
                    continue;

                bool dhcp = Convert.ToBoolean(obj["DHCPEnabled"]);
                settings.EnableDHCP = dhcp;

                if (dhcp)
                {
                    settings.DHCPIPAddress = GetAddress(obj, "IPAddress");
                    settings.DHCPSubnetMask = GetAddress(obj, "IPSubnet");
                    settings.DHCPDefaultGateway = GetAddress(obj, "DefaultIPGateway");
                }
                else
                {
                    settings.IPAddress = GetAddress(obj, "IPAddress");
                    settings.SubnetMask = GetAddress(obj, "IPSubnet");
                    settings.DefaultGateway = GetAddress(obj, "DefaultIPGateway");
                }
                ReadDNSFromRegistry(adapterId, dhcp, settings);
                break;
            }
            return settings;

        }

        public (bool success, string message) ApplySettings(NetworkSettings settings)
        {
            string adapterId = GetAdapterId(settings.AdapterName);

            if (string.IsNullOrEmpty(adapterId))
                return (false, $"Adapter '{settings.AdapterName}' not found.");

            try
            {
                using var managementClass = new ManagementClass("Win32_NetworkAdapterConfiguration");
                foreach (ManagementObject obj in managementClass.GetInstances())
                {
                    if (settings.EnableDHCP)
                    {
                        uint result = Convert.ToUInt32(obj.InvokeMethod("EnableDHCP", new object[] { }));
                        LogResult(result);
                        ResetAdapter(settings.AdapterName);
                        _logger.LogInformation("Network adapter reset after enabling DHCP.");
                    }
                    else
                    {
                        var newIp = new string[] { settings.IPAddress };
                        var newSubnet = new string[] { settings.SubnetMask };

                        if (string.IsNullOrEmpty(settings.DefaultGateway))
                        {
                            obj.InvokeMethod("EnableDHCP", new object[] { });
                            uint result = Convert.ToUInt32(obj.InvokeMethod("EnableStatic", new object[] { newIp, newSubnet }));
                            LogResult(result);
                        }
                        else
                        {
                            var newGateway = new string[] { settings.DefaultGateway };
                            uint result = Convert.ToUInt32(obj.InvokeMethod("EnableStatic", new object[] { newIp, newSubnet }));
                            LogResult(result);
                            obj.InvokeMethod("SetGateways", new object[] { newGateway });
                        }
                    }
                    ApplyDNS(obj, settings);
                    break;
                }
                return (true, "Settings applied successfully!");
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Failed to apply network settings.");
                return (false, e.Message);
            }
        }

        private void LogResult(uint result)
        {
            if (ReturnCodes.TryGetValue(result, out string? message))
            {
                if (result == 0 || result == 1)
                    _logger.LogInformation("WMI result {Code}: {Message}", result, message);
                else
                    _logger.LogError("WMI result {Code}: {Message}", result, message);
            }
            else
            {
                _logger.LogError("Undocumented WMI return code: {Code}", result);
            }
        }

        private void ApplyDNS(ManagementObject obj, NetworkSettings settings)
        {
            if (settings.ObtainDNSServerAutomatically ||
                (string.IsNullOrEmpty(settings.DNSServerAddress) && string.IsNullOrEmpty(settings.AltDNSServerAddress)))
            {
                obj.InvokeMethod("SetDNSServerSearchOrder", null);
                return;
            }

            var dns = new[] { settings.DNSServerAddress, settings.AltDNSServerAddress }.Where(x => !string.IsNullOrEmpty(x)).ToArray();

            obj.InvokeMethod("SetDNSServerSearchOrder", new object[] { dns });
        }

        private void ResetAdapter(string adapterName)
        {
            var query = new SelectQuery("Win32_NetworkAdapter", $"NetConnectionID='{adapterName}'");
            using var searcher = new ManagementObjectSearcher(query);

            foreach (ManagementObject result in searcher.Get())
            {
                try
                {
                    if (Convert.ToUInt32(result["NetConnectionStatus"]) == 2)
                    {
                        result.InvokeMethod("Disable", null);
                        Thread.Sleep(500);
                    }
                    result.InvokeMethod("Enable", null);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to reset adapter '{AdapterName}'.", adapterName);
                }
                finally
                {
                    result.Dispose();
                }
            }
        }

        private void ReadDNSFromRegistry(string adapterId, bool dhcpEnabled, NetworkSettings settings)
        {
            string path = $"HKEY_LOCAL_MACHINE\\SYSTEM\\CurrentControlSet\\Services\\Tcpip\\Parameters\\Interfaces\\{adapterId}";
            string? ns = Registry.GetValue(path, "NameServer", null) as string;

            if (string.IsNullOrEmpty(ns))
            {
                settings.ObtainDNSServerAutomatically = dhcpEnabled;
                return;
            }

            settings.ObtainDNSServerAutomatically = false;
            string[] parts = ns.Split(',');
            settings.DNSServerAddress = parts[0];
            if (parts.Length > 1)
                settings.AltDNSServerAddress = parts[1];
        }

        private string GetAdapterId(string adapterName)
        {
            foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.Name.Equals(adapterName, StringComparison.OrdinalIgnoreCase))
                    return nic.Id;
            }
            return "";
        }

        private string GetAddress(ManagementObject mo, string addressType)
        {
            try { return ((string[])mo[addressType])[0]; }
            catch { return ""; }
        }


    }
}
