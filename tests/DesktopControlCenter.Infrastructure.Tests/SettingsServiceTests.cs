using System.IO;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Models;
using DesktopControlCenter.Infrastructure.Settings;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace DesktopControlCenter.Infrastructure.Tests;

/// <summary>Round-trip, corruption and atomicity tests for the settings store.</summary>
public sealed class SettingsServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "dcc-settings-" + Guid.NewGuid().ToString("N"));

    private JsonSettingsService CreateService() =>
        new(new AppPaths(_root), NullLogger<JsonSettingsService>.Instance);

    [Fact]
    public async Task LoadAsync_WithoutFile_ReturnsDefaultsAndDoesNotThrow()
    {
        JsonSettingsService service = CreateService();

        AppSettings settings = await service.LoadAsync();

        Assert.Equal(ThemePreset.PureBlack, settings.Panel.Theme);
        Assert.False(settings.Clipboard.Enabled);
    }

    [Fact]
    public async Task SaveThenLoad_PreservesValues()
    {
        JsonSettingsService service = CreateService();
        AppSettings settings = await service.LoadAsync();
        settings.Panel.Theme = ThemePreset.Vivid;
        settings.Panel.EdgeMargin = 42;
        settings.Clipboard.Enabled = true;
        settings.Clipboard.RetentionLimit = 75;

        OperationResult<bool> saved = await service.UpdateAsync(settings);
        Assert.True(saved.IsSuccess);

        JsonSettingsService reopened = CreateService();
        AppSettings reloaded = await reopened.LoadAsync();

        Assert.Equal(ThemePreset.Vivid, reloaded.Panel.Theme);
        Assert.Equal(42, reloaded.Panel.EdgeMargin);
        Assert.True(reloaded.Clipboard.Enabled);
        Assert.Equal(75, reloaded.Clipboard.RetentionLimit);
    }

    [Fact]
    public async Task LoadAsync_CorruptFile_QuarantinesAndFallsBackToDefaults()
    {
        JsonSettingsService service = CreateService();
        Directory.CreateDirectory(Path.GetDirectoryName(service.SettingsFilePath)!);
        await File.WriteAllTextAsync(service.SettingsFilePath, "{ this is not json ");

        AppSettings settings = await service.LoadAsync();

        Assert.Equal(ThemePreset.PureBlack, settings.Panel.Theme);
        string[] quarantined = Directory.GetFiles(Path.Combine(_root, "backups"), "settings-corrupt-*.json");
        Assert.Single(quarantined);
    }

    [Fact]
    public async Task SaveAsync_WritesNoTemporaryFile()
    {
        JsonSettingsService service = CreateService();
        await service.LoadAsync();

        await service.SaveAsync();

        Assert.True(File.Exists(service.SettingsFilePath));
        Assert.False(File.Exists(service.SettingsFilePath + ".tmp"));
    }

    [Fact]
    public async Task ResetAsync_RestoresDefaultsOnDisk()
    {
        JsonSettingsService service = CreateService();
        AppSettings settings = await service.LoadAsync();
        // A non-default preset, so the reset assertion cannot pass by accident.
        settings.Panel.Theme = ThemePreset.Silver;
        await service.UpdateAsync(settings);

        AppSettings reset = await service.ResetAsync();

        Assert.Equal(ThemePreset.PureBlack, reset.Panel.Theme);

        JsonSettingsService reopened = CreateService();
        AppSettings reloaded = await reopened.LoadAsync();
        Assert.Equal(ThemePreset.PureBlack, reloaded.Panel.Theme);
    }

    [Fact]
    public async Task UpdateAsync_RaisesSettingsChanged()
    {
        JsonSettingsService service = CreateService();
        await service.LoadAsync();
        int raised = 0;
        service.SettingsChanged += (_, _) => raised++;

        await service.UpdateAsync(service.Current);

        Assert.Equal(1, raised);
    }

    /// <summary>Removes the temporary folder created for each test.</summary>
    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
