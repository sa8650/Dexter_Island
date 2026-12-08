using System.IO;
using DesktopControlCenter.Core.Common;
using Xunit;

namespace DesktopControlCenter.Core.Tests;

/// <summary>Verifies the folder layout and the sandbox containment check.</summary>
public sealed class AppPathsTests
{
    [Fact]
    public void DefaultRoot_IsUnderLocalAppData()
    {
        Assert.EndsWith(AppPaths.RootFolderName, AppPaths.DefaultRoot, StringComparison.Ordinal);
    }

    [Fact]
    public void ChildFolders_AreInsideRoot()
    {
        AppPaths paths = new(Path.Combine(Path.GetTempPath(), "dcc-paths-test"));

        Assert.True(paths.IsInsideRoot(paths.DatabaseFile));
        Assert.True(paths.IsInsideRoot(paths.SettingsFile));
        Assert.True(paths.IsInsideRoot(paths.LogsFolder));
    }

    [Fact]
    public void IsInsideRoot_RejectsTraversal()
    {
        string root = Path.Combine(Path.GetTempPath(), "dcc-paths-test");
        AppPaths paths = new(root);

        string escaped = Path.Combine(root, "..", "outside.txt");

        Assert.False(paths.IsInsideRoot(escaped));
    }

    [Fact]
    public void IsInsideRoot_RejectsEmpty()
    {
        AppPaths paths = new(Path.Combine(Path.GetTempPath(), "dcc-paths-test"));

        Assert.False(paths.IsInsideRoot("   "));
    }

    [Fact]
    public void EnsureCreated_CreatesEveryFolder()
    {
        string root = Path.Combine(Path.GetTempPath(), "dcc-" + Guid.NewGuid().ToString("N"));
        AppPaths paths = new(root);

        try
        {
            paths.EnsureCreated();

            Assert.True(Directory.Exists(paths.DatabaseFolder));
            Assert.True(Directory.Exists(paths.LogsFolder));
            Assert.True(Directory.Exists(paths.BackupsFolder));
            Assert.True(Directory.Exists(paths.CacheFolder));
            Assert.True(Directory.Exists(paths.SettingsFolder));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}
