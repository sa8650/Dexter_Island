using System.Text.Json;
using System.Text.Json.Nodes;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Models;
using Xunit;

namespace DesktopControlCenter.Core.Tests;

/// <summary>
/// Guards the settings schema v1 to v2 upgrade.
/// </summary>
/// <remarks>
/// The theme property changed both its type (number to string) and its meaning
/// (two values to four presets) between versions. A migration bug here would
/// silently reset a user's appearance, or worse, open their panel at a size the
/// responsive layout cannot render, so the upgrade path is covered directly.
/// </remarks>
public sealed class SettingsMigrationTests
{
    [Theory]
    [InlineData(0, ThemePreset.System)]
    [InlineData(1, ThemePreset.Silver)]
    [InlineData(2, ThemePreset.PureBlack)]
    public void LegacyNumericTheme_MapsOntoAPreset(int legacy, ThemePreset expected)
    {
        JsonObject root = Parse($$"""
            { "schemaVersion": 1, "panel": { "theme": {{legacy}} } }
            """);

        Assert.True(SettingsMigration.Apply(root));
        Assert.Equal(expected.ToString(), root["panel"]!["theme"]!.GetValue<string>());
    }

    [Fact]
    public void LegacyStringTheme_IsAlsoAccepted()
    {
        // A hand-edited file may quote the number; the migration tolerates it.
        JsonObject root = Parse("""
            { "schemaVersion": 1, "panel": { "theme": "2" } }
            """);

        Assert.True(SettingsMigration.Apply(root));
        Assert.Equal(nameof(ThemePreset.PureBlack), root["panel"]!["theme"]!.GetValue<string>());
    }

    [Fact]
    public void Apply_BumpsTheSchemaVersion()
    {
        JsonObject root = Parse("""
            { "schemaVersion": 1, "panel": { } }
            """);

        Assert.True(SettingsMigration.Apply(root));
        Assert.Equal(SettingsMigration.CurrentVersion, root["schemaVersion"]!.GetValue<int>());
    }

    [Fact]
    public void Apply_IsIdempotent()
    {
        JsonObject root = Parse("""
            { "schemaVersion": 1, "panel": { "theme": 2, "panelWidth": 420 } }
            """);

        Assert.True(SettingsMigration.Apply(root));
        string once = root.ToJsonString();

        // A second run must be a no-op; otherwise every load would rewrite the file.
        Assert.False(SettingsMigration.Apply(root));
        Assert.Equal(once, root.ToJsonString());
    }

    [Fact]
    public void Apply_LeavesACurrentDocumentAlone()
    {
        JsonObject root = Parse($$"""
            { "schemaVersion": {{SettingsMigration.CurrentVersion}}, "panel": { "theme": "Silver" } }
            """);

        Assert.False(SettingsMigration.Apply(root));
        Assert.Equal(nameof(ThemePreset.Silver), root["panel"]!["theme"]!.GetValue<string>());
    }

    [Fact]
    public void Apply_RaisesOnlyThePanelSizeThatIsOutOfRange()
    {
        // Version 1 allowed a 420 DIP width, which the responsive layout cannot
        // render; 620 DIP of height was always valid and must be left alone.
        JsonObject root = Parse("""
            { "schemaVersion": 1, "panel": { "panelWidth": 420, "panelHeight": 620 } }
            """);

        Assert.True(SettingsMigration.Apply(root));

        Assert.Equal(PanelLayout.MinPanelWidth, root["panel"]!["panelWidth"]!.GetValue<double>());
        Assert.Equal(620, root["panel"]!["panelHeight"]!.GetValue<double>());
    }

    [Fact]
    public void Apply_LeavesAnAcceptablePanelSizeUntouched()
    {
        JsonObject root = Parse("""
            { "schemaVersion": 1, "panel": { "panelWidth": 960, "panelHeight": 680 } }
            """);

        SettingsMigration.Apply(root);

        Assert.Equal(960, root["panel"]!["panelWidth"]!.GetValue<double>());
        Assert.Equal(680, root["panel"]!["panelHeight"]!.GetValue<double>());
    }

    [Fact]
    public void Apply_HandlesAMissingVersionAsLegacy()
    {
        // Documents written before the version field existed are version 1.
        JsonObject root = Parse("""
            { "panel": { "theme": 1 } }
            """);

        Assert.True(SettingsMigration.Apply(root));
        Assert.Equal(nameof(ThemePreset.Silver), root["panel"]!["theme"]!.GetValue<string>());
    }

    [Fact]
    public void Apply_DoesNotThrowOnAnEmptyDocument() =>
        Assert.True(SettingsMigration.Apply(Parse("{}")));

    [Fact]
    public void ApplyToText_ReturnsTheOriginalTextWhenNothingChanged()
    {
        string json = $$"""
            { "schemaVersion": {{SettingsMigration.CurrentVersion}} }
            """;

        Assert.Equal(json, SettingsMigration.ApplyToText(json));
    }

    [Fact]
    public void MigratedDocument_DeserializesIntoTheCurrentModel()
    {
        // End to end: the migrated text must bind cleanly, which is the only thing
        // that actually matters to the running application.
        string migrated = SettingsMigration.ApplyToText("""
            { "schemaVersion": 1, "panel": { "theme": 2, "panelWidth": 420 } }
            """);

        AppSettings? settings = JsonSerializer.Deserialize<AppSettings>(migrated, JsonOptions());

        Assert.NotNull(settings);
        Assert.Equal(ThemePreset.PureBlack, settings.Panel.Theme);
        Assert.Equal(PanelLayout.MinPanelWidth, settings.Panel.PanelWidth);
    }

    private static JsonSerializerOptions JsonOptions() => new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    private static JsonObject Parse(string json) =>
        JsonNode.Parse(json) as JsonObject
        ?? throw new InvalidOperationException("The test document was not a JSON object.");
}
