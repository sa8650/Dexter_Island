using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using DesktopControlCenter.SystemMonitor.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace DesktopControlCenter.SystemMonitor.Tests;

/// <summary>
/// System monitor coverage using simulated hardware only. No test reads real
/// sensors, temperatures or personal counters.
/// </summary>
public sealed class MonitorTests
{
    [Fact]
    public void NetworkRateCalculator_FirstSampleHasNoRate()
    {
        NetworkRateCalculator calculator = new();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        (double? download, double? upload) = calculator.Update(1_000, 500, now);

        Assert.Null(download);
        Assert.Null(upload);
    }

    [Fact]
    public void NetworkRateCalculator_ComputesBytesPerSecond()
    {
        NetworkRateCalculator calculator = new();
        DateTimeOffset start = DateTimeOffset.UtcNow;

        calculator.Update(0, 0, start);
        (double? download, double? upload) = calculator.Update(2_048, 1_024, start.AddSeconds(2));

        Assert.Equal(1_024, download!.Value, 3);
        Assert.Equal(512, upload!.Value, 3);
    }

    [Fact]
    public void NetworkRateCalculator_HandlesCounterReset()
    {
        NetworkRateCalculator calculator = new();
        DateTimeOffset start = DateTimeOffset.UtcNow;

        calculator.Update(10_000, 10_000, start);
        (double? download, double? upload) = calculator.Update(0, 0, start.AddSeconds(1));

        Assert.Equal(0, download!.Value);
        Assert.Equal(0, upload!.Value);
    }

    [Fact]
    public void NetworkRateCalculator_IgnoresNearZeroIntervals()
    {
        NetworkRateCalculator calculator = new();
        DateTimeOffset start = DateTimeOffset.UtcNow;

        calculator.Update(0, 0, start);
        (double? download, _) = calculator.Update(1_000, 0, start.AddMilliseconds(10));

        Assert.Null(download);
    }

    [Fact]
    public void MemoryComputation_IsConsistent()
    {
        (long total, long used, long available) = WindowsMemoryProvider.ComputeUsage(16_000, 6_000);

        Assert.Equal(16_000, total);
        Assert.Equal(10_000, used);
        Assert.Equal(6_000, available);
    }

    [Fact]
    public void MemoryComputation_ClampsAvailableToTotal()
    {
        (_, long used, long available) = WindowsMemoryProvider.ComputeUsage(1_000, 5_000);

        Assert.Equal(0, used);
        Assert.Equal(1_000, available);
    }

    [Fact]
    public void Temperature_ConvertsTenthsKelvinToCelsius()
    {
        // 2981 tenths of a kelvin = 298.1 K = 24.95 C
        double celsius = WindowsTemperatureProvider.KelvinTenthsToCelsius(2981);

        Assert.Equal(24.95, celsius, 2);
    }

    [Theory]
    [InlineData(-40, false)]
    [InlineData(25, true)]
    [InlineData(129, false)]
    [InlineData(double.NaN, false)]
    public void Temperature_RejectsImplausibleValues(double celsius, bool expected)
    {
        Assert.Equal(expected, WindowsTemperatureProvider.IsPlausible(celsius));
    }

    [Fact]
    public void MetricsHistory_KeepsNewestSamples()
    {
        MetricsHistory history = new(3);
        history.Add(10);
        history.Add(20);
        history.Add(30);
        history.Add(40);

        Assert.Equal(new double[] { 20, 30, 40 }, history.ToArray());
        Assert.Equal(3, history.Count);
    }

    [Fact]
    public void MetricsHistory_IgnoresUnavailableSamples()
    {
        MetricsHistory history = new(4);
        history.Add(null);
        history.Add(double.NaN);
        history.Add(50);

        Assert.Single(history.ToArray());
        Assert.Equal(50, history.Average()!.Value);
    }

    [Fact]
    public void MetricsHistory_CopyToAvoidsOvershoot()
    {
        MetricsHistory history = new(2);
        history.Add(1);
        history.Add(2);

        Span<double> buffer = stackalloc double[5];
        int written = history.CopyTo(buffer);

        Assert.Equal(2, written);
        Assert.Equal(1, buffer[0]);
        Assert.Equal(2, buffer[1]);
    }

    [Fact]
    public void Aggregator_CombinesProviders()
    {
        MetricsAggregator aggregator = BuildAggregator(
            cpu: 42.5,
            memory: (16_000, 4_000, 12_000),
            disks: [new DiskMetrics("C:\\", "System", 100, 25, true)],
            gpu: 12.5,
            cpuTemperature: 55.0);

        SystemMetrics metrics = aggregator.Capture(new MetricsAggregator.SamplingOptions(true, true, true));

        Assert.Equal(42.5, metrics.CpuUsagePercent);
        Assert.Equal(16_000, metrics.MemoryTotalBytes);
        Assert.Single(metrics.Disks);
        Assert.Equal(12.5, metrics.GpuUsagePercent);
        Assert.Equal(55.0, metrics.CpuTemperatureCelsius);
    }

    [Fact]
    public void Aggregator_ReportsUnavailableWithoutInventingValues()
    {
        MetricsAggregator aggregator = BuildAggregator(cpu: null, cpuTemperature: null, gpuTemperature: null);

        SystemMetrics metrics = aggregator.Capture(new MetricsAggregator.SamplingOptions(true, true, true));

        Assert.Null(metrics.CpuUsagePercent);
        Assert.Null(metrics.CpuTemperatureCelsius);
        Assert.Null(metrics.GpuTemperatureCelsius);
    }

    [Fact]
    public void Aggregator_SurvivesFailingProvider()
    {
        ICpuUsageProvider cpu = Substitute.For<ICpuUsageProvider>();
        cpu.IsSupported.Returns(true);
        cpu.ReadPercent(Arg.Any<CancellationToken>()).Returns(_ => throw new InvalidOperationException("hardware gone"));

        MetricsAggregator aggregator = BuildAggregator(cpuProvider: cpu);

        SystemMetrics metrics = aggregator.Capture(MetricsAggregator.SamplingOptions.Default);

        Assert.Null(metrics.CpuUsagePercent);
        Assert.NotNull(metrics.MemoryTotalBytes);
    }

    [Fact]
    public void Aggregator_HonoursOptionalMetricFlags()
    {
        MetricsAggregator aggregator = BuildAggregator(gpu: 50, cpuTemperature: 60);

        SystemMetrics metrics = aggregator.Capture(new MetricsAggregator.SamplingOptions(false, false, false));

        Assert.Null(metrics.GpuUsagePercent);
        Assert.Null(metrics.CpuTemperatureCelsius);
        Assert.Empty(metrics.Disks);
    }

    private static MetricsAggregator BuildAggregator(
        double? cpu = 25,
        (long Total, long Used, long Available)? memory = null,
        IReadOnlyList<DiskMetrics>? disks = null,
        double? gpu = null,
        double? cpuTemperature = null,
        double? gpuTemperature = null,
        ICpuUsageProvider? cpuProvider = null)
    {
        ICpuUsageProvider cpuMock = cpuProvider ?? Substitute.For<ICpuUsageProvider>();
        if (cpuProvider is null)
        {
            cpuMock.IsSupported.Returns(true);
            cpuMock.ReadPercent(Arg.Any<CancellationToken>()).Returns(cpu);
        }

        IMemoryProvider memoryProvider = Substitute.For<IMemoryProvider>();
        memoryProvider.IsSupported.Returns(true);
        memoryProvider.Read().Returns(memory ?? (16_000, 4_000, 12_000));

        IDiskProvider diskProvider = Substitute.For<IDiskProvider>();
        diskProvider.IsSupported.Returns(true);
        diskProvider.Read(Arg.Any<CancellationToken>()).Returns(disks ?? []);

        INetworkProvider networkProvider = Substitute.For<INetworkProvider>();
        networkProvider.IsSupported.Returns(true);
        networkProvider.Read(Arg.Any<DateTimeOffset>()).Returns(new NetworkMetrics(100, 50, 1, 1, true));

        IBatteryProvider batteryProvider = Substitute.For<IBatteryProvider>();
        batteryProvider.IsSupported.Returns(true);
        batteryProvider.Read().Returns(new BatteryMetrics(80, false, TimeSpan.FromHours(2), true));

        IGpuProvider gpuProvider = Substitute.For<IGpuProvider>();
        gpuProvider.IsSupported.Returns(true);
        gpuProvider.ReadPercent().Returns(gpu);

        ITemperatureProvider temperatureProvider = Substitute.For<ITemperatureProvider>();
        temperatureProvider.IsSupported.Returns(true);
        temperatureProvider.ReadCpuCelsius().Returns(cpuTemperature);
        temperatureProvider.ReadGpuCelsius().Returns(gpuTemperature);

        return new MetricsAggregator(
            cpuMock,
            memoryProvider,
            diskProvider,
            networkProvider,
            batteryProvider,
            gpuProvider,
            temperatureProvider,
            NullLogger<MetricsAggregator>.Instance);
    }
}
