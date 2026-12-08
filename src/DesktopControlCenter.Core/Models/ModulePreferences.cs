using System.IO;

namespace DesktopControlCenter.Core.Models;

/// <summary>
/// Which top-level modules the user has chosen to show, and in what order.
/// </summary>
/// <remarks>
/// Module identity is a stable string id rather than an enum so that a future
/// module can be added without renumbering persisted data. Unknown ids are
/// dropped and missing ids are appended, which makes the stored list forward and
/// backward compatible.
/// </remarks>
public sealed class ModulePreferences
{
    /// <summary>Ordered list of enabled module identifiers.</summary>
    public List<string> EnabledModules { get; set; } = [];

    /// <summary>Ordered list of every module the user has ever seen, including disabled ones.</summary>
    public List<string> ModuleOrder { get; set; } = [];
}

/// <summary>
/// Canonical module identifiers used by navigation, ordering and settings.
/// </summary>
public static class ModuleIds
{
    /// <summary>Home dashboard.</summary>
    public const string Home = "home";

    /// <summary>System performance dashboard.</summary>
    public const string System = "system";

    /// <summary>Productivity hub (clipboard, notes, tasks, calendar, focus, calculator).</summary>
    public const string Productivity = "productivity";

    /// <summary>Application launcher.</summary>
    public const string Launcher = "launcher";

    /// <summary>Settings. Always available so a user can never lock themselves out.</summary>
    public const string Settings = "settings";

    /// <summary>Every module in default display order.</summary>
    public static IReadOnlyList<string> DefaultOrder { get; } =
        [Home, System, Productivity, Launcher, Settings];

    /// <summary>Modules the user may disable. Settings is deliberately absent.</summary>
    public static IReadOnlyList<string> Configurable { get; } = [Home, System, Productivity, Launcher];

    /// <summary>Returns true when an identifier is a known module.</summary>
    /// <param name="id">Candidate identifier.</param>
    public static bool IsKnown(string? id) => id is not null && DefaultOrder.Contains(id, StringComparer.Ordinal);
}

/// <summary>
/// Resolves the persisted module lists into a consistent, always-usable state.
/// </summary>
public static class ModuleOrdering
{
    /// <summary>
    /// Produces the effective order and enabled set.
    /// </summary>
    /// <param name="preferences">Stored preferences; may be null or partial.</param>
    /// <returns>
    /// An order containing every known module exactly once, and the enabled set.
    /// Settings is always enabled, and Home is always enabled because it is the
    /// destination the panel opens on.
    /// </returns>
    public static (IReadOnlyList<string> Order, IReadOnlyList<string> Enabled) Resolve(ModulePreferences? preferences)
    {
        List<string> stored = preferences?.ModuleOrder ?? [];
        List<string> order = [];

        // Keep the user's order, but only for ids that still exist and only once.
        foreach (string id in stored)
        {
            if (ModuleIds.IsKnown(id) && !order.Contains(id, StringComparer.Ordinal))
            {
                order.Add(id);
            }
        }

        // Append anything the user has never seen, in canonical order.
        foreach (string id in ModuleIds.DefaultOrder)
        {
            if (!order.Contains(id, StringComparer.Ordinal))
            {
                order.Add(id);
            }
        }

        List<string> enabledIds = preferences?.EnabledModules ?? [];
        List<string> enabled = [.. ModuleIds.DefaultOrder.Where(id => enabledIds.Contains(id, StringComparer.Ordinal))];

        // First run: no stored enabled list means "everything on".
        if (enabled.Count == 0)
        {
            enabled = [.. ModuleIds.Configurable, ModuleIds.Settings];
        }

        // Settings must never be disableable, and the panel needs Home to open on.
        foreach (string mandatory in new[] { ModuleIds.Settings, ModuleIds.Home })
        {
            if (!enabled.Contains(mandatory, StringComparer.Ordinal))
            {
                enabled.Add(mandatory);
            }
        }

        return (order, [.. order.Where(id => enabled.Contains(id, StringComparer.Ordinal))]);
    }

    /// <summary>
    /// True when a module can be hidden from the navigation strip.
    /// </summary>
    /// <param name="id">Module identifier.</param>
    /// <remarks>
    /// Home and Settings are structural: the panel opens on Home and Settings is
    /// the only place modules can be re-enabled, so hiding either would leave the
    /// user with no way back.
    /// </remarks>
    public static bool CanBeDisabled(string id) =>
        !string.Equals(id, ModuleIds.Home, StringComparison.Ordinal) &&
        !string.Equals(id, ModuleIds.Settings, StringComparison.Ordinal);

    /// <summary>True when a module is enabled in the resolved list.</summary>
    /// <param name="enabled">Resolved enabled list.</param>
    /// <param name="id">Module identifier.</param>
    public static bool IsEnabled(IReadOnlyList<string> enabled, string id) =>
        enabled.Contains(id, StringComparer.Ordinal);

    /// <summary>
    /// Returns a new order with <paramref name="id"/> moved by <paramref name="offset"/> places.
    /// </summary>
    /// <param name="order">Current order.</param>
    /// <param name="id">Module to move.</param>
    /// <param name="offset">Negative to move up, positive to move down.</param>
    /// <returns>The reordered list; unchanged when the move is out of range.</returns>
    public static IReadOnlyList<string> Move(IReadOnlyList<string> order, string id, int offset)
    {
        List<string> copy = [.. order];
        int index = copy.IndexOf(id);
        int target = index + offset;

        if (index < 0 || target < 0 || target >= copy.Count)
        {
            return copy;
        }

        (copy[index], copy[target]) = (copy[target], copy[index]);
        return copy;
    }
}
