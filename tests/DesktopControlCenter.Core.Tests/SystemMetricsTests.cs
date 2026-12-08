using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Models;
using Xunit;

namespace DesktopControlCenter.Core.Tests;

/// <summary>Derived metric arithmetic, including the "unavailable" paths.</summary>
public sealed class SystemMetricsTests
{
    [Fact]
    public void MemoryUsageRatio_ComputedFromTotals()
    {
        SystemMetrics metrics = Create(memoryTotal: 16L * 1024 * 1024 * 1024, memoryUsed: 4L * 1024 * 1024 * 1024);

        Assert.Equal(0.25, metrics.MemoryUsageRatio!.Value, 3);
    }

    [Fact]
    public void MemoryUsageRatio_NullWhenTotalUnknown()
    {
        SystemMetrics metrics = Create(memoryTotal: null, memoryUsed: null);

        Assert.Null(metrics.MemoryUsageRatio);
    }

    [Fact]
    public void MemoryAvailableResolved_DerivesWhenMissing()
    {
        SystemMetrics metrics = Create(memoryTotal: 1000, memoryUsed: 400, memoryAvailable: null);

        Assert.Equal(600, metrics.MemoryAvailableResolved);
    }

    [Fact]
    public void StorageTotals_AggregateAcrossDrives()
    {
        SystemMetrics metrics = SystemMetrics.Empty with
        {
            Disks =
            [
                new DiskMetrics("C:\\", "System", 1000, 250, true),
                new DiskMetrics("D:\\", "Data", 3000, 750, true),
            ],
        };

        Assert.Equal(4000, metrics.StorageTotalBytes);
        Assert.Equal(1000, metrics.StorageFreeBytes);
        Assert.Equal(0.75, metrics.StorageUsageRatio!.Value, 3);
    }

    [Fact]
    public void StorageTotals_NullWhenNoDrives()
    {
        SystemMetrics metrics = SystemMetrics.Empty with { Disks = [] };

        Assert.Null(metrics.StorageTotalBytes);
        Assert.Null(metrics.StorageUsageRatio);
    }

    [Fact]
    public void DiskMetrics_NotReady_ReportsNoRatio()
    {
        DiskMetrics disk = new("E:\\", string.Empty, 0, 0, IsReady: false);

        Assert.Null(disk.UsageRatio);
        Assert.Equal(0, disk.UsedBytes);
    }

    [Fact]
    public void TaskItem_IsOverdue_OnlyForIncompletePastDates()
    {
        TaskItem overdue = new() { DueDate = DateTimeOffset.Now.AddDays(-2), IsCompleted = false };
        TaskItem completed = new() { DueDate = DateTimeOffset.Now.AddDays(-2), IsCompleted = true };
        TaskItem future = new() { DueDate = DateTimeOffset.Now.AddDays(2), IsCompleted = false };

        Assert.True(overdue.IsOverdue);
        Assert.False(completed.IsOverdue);
        Assert.False(future.IsOverdue);
    }

    [Fact]
    public void Note_DisplayTitle_FallsBackToFirstBodyLine()
    {
        Note note = new() { Body = "\n\nShopping list\nmilk" };

        Assert.Equal("Shopping list", note.DisplayTitle);
    }

    [Fact]
    public void Note_DisplayTitle_UsesUntitledWhenEmpty()
    {
        Assert.Equal("Untitled note", new Note().DisplayTitle);
    }

    [Fact]
    public void ClipboardEntry_Preview_FlattensNewlines()
    {
        ClipboardEntry entry = new() { Content = "line one\r\nline two" };

        Assert.Equal("line one  line two", entry.Preview);
    }

    private static SystemMetrics Create(
        long? memoryTotal = null,
        long? memoryUsed = null,
        long? memoryAvailable = null) =>
        SystemMetrics.Empty with
        {
            MemoryTotalBytes = memoryTotal,
            MemoryUsedBytes = memoryUsed,
            MemoryAvailableBytes = memoryAvailable,
        };
}
