using System.Net.NetworkInformation;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using Microsoft.Extensions.Logging;

namespace DesktopControlCenter.SystemMonitor.Services;

/// <summary>
/// Network throughput from the IPv4 statistics of every operational interface.
/// </summary>
/// <remarks>
/// Virtual and loopback adapters that report no traffic are ignored so the
/// dashboard shows the numbers a user would recognise from Task Manager.
/// </remarks>
public sealed class WindowsNetworkProvider : INetworkProvider
{
    private readonly ILogger<WindowsNetworkProvider> _logger;
    private readonly NetworkRateCalculator _calculator = new();

    /// <summary>Creates the provider.</summary>
    /// <param name="logger">Logger for diagnostics.</param>
    public WindowsNetworkProvider(ILogger<WindowsNetworkProvider> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        IsSupported = OperatingSystem.IsWindows();
    }

    /// <inheritdoc />
    public bool IsSupported { get; }

    /// <inheritdoc />
    public NetworkMetrics Read(DateTimeOffset capturedAt)
    {
        if (!IsSupported)
        {
            return NetworkMetrics.None;
        }

        long received = 0;
        long sent = 0;
        bool connected = false;

        try
        {
            foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up)
                {
                    continue;
                }

                if (nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                {
                    continue;
                }

                IPv4InterfaceStatistics statistics;
                try
                {
                    statistics = nic.GetIPv4Statistics();
                }
                catch (NetworkInformationException)
                {
                    continue;
                }

                long interfaceReceived = statistics.BytesReceived;
                long interfaceSent = statistics.BytesSent;

                received += interfaceReceived;
                sent += interfaceSent;

                if (interfaceReceived > 0 || interfaceSent > 0)
                {
                    connected = true;
                }
            }
        }
        catch (Exception ex) when (ex is NetworkInformationException or PlatformNotSupportedException)
        {
            _logger.LogDebug(ex, "Network statistics are unavailable.");
            return NetworkMetrics.None;
        }

        (double? download, double? upload) = _calculator.Update(received, sent, capturedAt);
        return new NetworkMetrics(download, upload, received, sent, connected);
    }
}
