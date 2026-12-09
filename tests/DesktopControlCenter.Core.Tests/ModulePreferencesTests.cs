using DesktopControlCenter.Core.Models;
using Xunit;

namespace DesktopControlCenter.Core.Tests;

/// <summary>
/// Guards module enable/disable and ordering, which the navigation strip depends
/// on and which is persisted across restarts.
/// </summary>
/// <remarks>
/// The dangerous failure mode here is an unusable panel: a stored preference that
/// hides every module, or reorders Settings out of reach, would leave the user
/// with no way to fix it. Those cases are the point of most of these tests.
/// </remarks>
public sealed class ModulePreferencesTests
{
    [Fact]
    public void FirstRun_EnablesEveryModuleInTheDefaultOrder()
    {
        (IReadOnlyList<string> order, IReadOnlyList<string> enabled) =
            ModuleOrdering.Resolve(new ModulePreferences());

        Assert.Equal(
            [ModuleIds.Home, ModuleIds.System, ModuleIds.Productivity, ModuleIds.Launcher, ModuleIds.Settings],
            [.. order]);
        Assert.Equal(
            [ModuleIds.Home, ModuleIds.System, ModuleIds.Productivity, ModuleIds.Launcher, ModuleIds.Settings],
            [.. enabled]);
    }

    [Fact]
    public void Resolve_NeverDropsAModuleFromTheOrder()
    {
        // A stored order that omits modules must be completed, not trusted, or a
        // module would become permanently unreachable.
        (IReadOnlyList<string> order, _) = ModuleOrdering.Resolve(new ModulePreferences
        {
            ModuleOrder = [ModuleIds.Launcher],
        });

        Assert.Equal(ModuleIds.Launcher, order[0]);

        foreach (string id in ModuleIds.DefaultOrder)
        {
            Assert.Contains(id, order);
        }
    }

    [Fact]
    public void Resolve_IgnoresUnknownIdentifiers()
    {
        (IReadOnlyList<string> order, IReadOnlyList<string> enabled) = ModuleOrdering.Resolve(new ModulePreferences
        {
            ModuleOrder = ["not-a-module", ModuleIds.Home],
            EnabledModules = ["not-a-module", ModuleIds.Home],
        });

        Assert.DoesNotContain("not-a-module", order);
        Assert.DoesNotContain("not-a-module", enabled);
    }

    [Fact]
    public void Resolve_KeepsHomeAndSettingsEvenWhenTheyAreNotEnabled()
    {
        (_, IReadOnlyList<string> enabled) = ModuleOrdering.Resolve(new ModulePreferences
        {
            EnabledModules = [ModuleIds.Launcher],
        });

        Assert.Contains(ModuleIds.Home, enabled);
        Assert.Contains(ModuleIds.Settings, enabled);
        Assert.Contains(ModuleIds.Launcher, enabled);
        Assert.DoesNotContain(ModuleIds.System, enabled);
        Assert.DoesNotContain(ModuleIds.Productivity, enabled);
    }

    [Fact]
    public void Resolve_HonoursTheStoredOrderAsAPrefix()
    {
        // A stored order that names only some modules keeps those first and has the
        // rest appended. No enabled list means "everything on", so all five appear.
        (IReadOnlyList<string> order, IReadOnlyList<string> enabled) = ModuleOrdering.Resolve(new ModulePreferences
        {
            ModuleOrder = [ModuleIds.Settings, ModuleIds.Launcher, ModuleIds.Home],
        });

        Assert.Equal([ModuleIds.Settings, ModuleIds.Launcher, ModuleIds.Home], [.. order.Take(3)]);
        Assert.Equal(ModuleIds.DefaultOrder.Count, order.Count);
        Assert.Equal([.. order], [.. enabled]);
    }

    [Fact]
    public void CanBeDisabled_LocksOnlyHomeAndSettings()
    {
        Assert.False(ModuleIds.CanBeDisabled(ModuleIds.Home));
        Assert.False(ModuleIds.CanBeDisabled(ModuleIds.Settings));
        Assert.True(ModuleIds.CanBeDisabled(ModuleIds.System));
        Assert.True(ModuleIds.CanBeDisabled(ModuleIds.Productivity));
        Assert.True(ModuleIds.CanBeDisabled(ModuleIds.Launcher));
    }

    [Fact]
    public void Move_ReordersWithinBounds()
    {
        IReadOnlyList<string> moved = ModuleOrdering.Move(
            ModuleIds.DefaultOrder,
            ModuleIds.Launcher,
            -1);

        Assert.Equal(
            [ModuleIds.Home, ModuleIds.System, ModuleIds.Launcher, ModuleIds.Productivity, ModuleIds.Settings],
            [.. moved]);
    }

    [Fact]
    public void Move_AtTheEdgesIsANoOp()
    {
        // Pressing "move up" on the first entry must not wrap it to the end.
        Assert.Equal(
            [.. ModuleIds.DefaultOrder],
            ModuleOrdering.Move(ModuleIds.DefaultOrder, ModuleIds.Home, -1));

        Assert.Equal(
            [.. ModuleIds.DefaultOrder],
            ModuleOrdering.Move(ModuleIds.DefaultOrder, ModuleIds.Settings, 1));
    }

    [Fact]
    public void Move_UnknownModuleLeavesTheOrderAlone() =>
        Assert.Equal(
            [.. ModuleIds.DefaultOrder],
            ModuleOrdering.Move(ModuleIds.DefaultOrder, "not-a-module", 1));
}
