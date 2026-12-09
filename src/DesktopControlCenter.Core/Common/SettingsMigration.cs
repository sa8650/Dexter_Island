using System.Text.Json;
using System.Text.Json.Nodes;
using DesktopControlCenter.Core.Models;

namespace DesktopControlCenter.Core.Common;

/// <summary>
/// Upgrades a persisted <c>settings.json</c> document to the current schema.
/// </summary>
/// <remarks>
/// Version 1 stored a two-value <c>theme</c> number (0 = system, 1 = light,
/// 2 = dark). Version 2 replaces it with a four-preset string, so the same
/// property name changes both type and domain. Migrating the raw JSON before
/// deserializing is the only way to keep that distinction — after binding, the
/// old numbers and the new ones are indistinguishable.
/// </remarks>
public static class SettingsMigration
{
    /// <summary>Schema version written by the current application.</summary>
    public const int CurrentVersion = 2;

    /// <summary>Schema version that used the two-value theme axis.</summary>
    public const int LegacyThemeVersion = 1;

    /// <summary>
    /// Rewrites a raw settings document into the current schema.
    /// </summary>
    /// <param name="root">Parsed JSON document. Modified in place.</param>
    /// <returns>
    /// True when the document was changed. A caller that sees true should save
    /// the settings so the migration is not repeated.
    /// </returns>
    public static bool Apply(JsonObject root)
    {
        if (root is null)
        {
            return false;
        }

        int version = ReadVersion(root);
        if (version >= CurrentVersion)
        {
            return false;
        }

        if (root["panel"] is JsonObject panel)
        {
            if (version <= LegacyThemeVersion)
            {
                MigrateTheme(panel);
            }

            DropOutOfRangePanelSize(panel);
        }

        // Module preferences did not exist in version 1; the defaults resolved by
        // ModuleOrdering are correct, so nothing needs to be written here.
        root["schemaVersion"] = CurrentVersion;
        return true;
    }

    private static int ReadVersion(JsonObject root)
    {
        if (root.TryGetPropertyValue("schemaVersion", out JsonNode? node) &&
            node is JsonValue value &&
            value.TryGetValue(out int version))
        {
            return version;
        }

        return LegacyThemeVersion;
    }

    private static void MigrateTheme(JsonObject panel)
    {
        if (!panel.TryGetPropertyValue("theme", out JsonNode? node) || node is not JsonValue value)
        {
            return;
        }

        // The v1 document wrote the enum as a number; be tolerant of a string too.
        int legacy = value.TryGetValue(out int number)
            ? number
            : value.TryGetValue(out string? text) && int.TryParse(text, out int parsed) ? parsed : 0;

        panel["theme"] = legacy switch
        {
            1 => ThemePreset.Silver.ToString(),
            2 => ThemePreset.PureBlack.ToString(),
            _ => ThemePreset.System.ToString(),
        };
    }

    /// <summary>
    /// Version 1 allowed widths as low as 420 DIP, which the responsive layout
    /// cannot render without clipping. Clamping here keeps an upgraded user's
    /// panel usable instead of silently opening too narrow.
    /// </summary>
    private static void DropOutOfRangePanelSize(JsonObject panel)
    {
        ClampNumber(panel, "panelWidth", PanelLayout.MinPanelWidth, PanelLayout.MaxPanelWidth);
        ClampNumber(panel, "panelHeight", PanelLayout.MinPanelHeight, PanelLayout.MaxPanelHeight);
    }

    private static void ClampNumber(JsonObject panel, string property, double min, double max)
    {
        if (panel.TryGetPropertyValue(property, out JsonNode? node) &&
            node is JsonValue value &&
            value.TryGetValue(out double number) &&
            (number < min || number > max))
        {
            panel[property] = Math.Clamp(number, min, max);
        }
    }

    /// <summary>Convenience wrapper that migrates a JSON string.</summary>
    /// <param name="json">Raw settings document.</param>
    /// <returns>The migrated document, or the original text when no change was needed.</returns>
    /// <exception cref="JsonException">The document is not valid JSON.</exception>
    public static string ApplyToText(string json)
    {
        JsonNode? parsed = JsonNode.Parse(json);
        if (parsed is not JsonObject root)
        {
            return json;
        }

        return Apply(root)
            ? root.ToJsonString(new JsonSerializerOptions { WriteIndented = true })
            : json;
    }
}
