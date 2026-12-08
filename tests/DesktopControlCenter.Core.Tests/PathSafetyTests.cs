using System.IO;
using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Models;
using Xunit;

namespace DesktopControlCenter.Core.Tests;

/// <summary>
/// Path validation is the launcher's first line of defence; these tests cover
/// traversal, device paths, script extensions and URL schemes.
/// </summary>
public sealed class PathSafetyTests
{
    [Fact]
    public void ValidateFilePath_AcceptsExistingFileInTemp()
    {
        string file = Path.Combine(Path.GetTempPath(), $"dcc-{Guid.NewGuid():N}.txt");
        File.WriteAllText(file, "test");
        try
        {
            Assert.True(PathSafety.ValidateFilePath(file).IsSuccess);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void ValidateFilePath_RejectsRelativePath()
    {
        Assert.False(PathSafety.ValidateFilePath("notes.txt").IsSuccess);
    }

    [Fact]
    public void ValidateFilePath_RejectsMissingTarget()
    {
        string missing = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.exe");
        Assert.False(PathSafety.ValidateFilePath(missing).IsSuccess);
    }

    [Theory]
    [InlineData(".ps1")]
    [InlineData(".bat")]
    [InlineData(".cmd")]
    [InlineData(".vbs")]
    [InlineData(".js")]
    [InlineData(".reg")]
    [InlineData(".hta")]
    public void ValidateFilePath_RejectsScriptExtensions(string extension)
    {
        string path = Path.Combine(Path.GetTempPath(), "payload" + extension);
        OperationResult<bool> result = PathSafety.ValidateFilePath(path, requireExists: false);

        Assert.False(result.IsSuccess);
        Assert.Contains("not launched", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ValidateFilePath_RejectsDevicePath()
    {
        Assert.False(PathSafety.ValidateFilePath(@"\\?\C:\Windows\notepad.exe", requireExists: false).IsSuccess);
    }

    [Fact]
    public void ValidateFilePath_RejectsNullBytes()
    {
        Assert.False(PathSafety.ValidateFilePath("C:\\temp\\file\0.txt", requireExists: false).IsSuccess);
    }

    [Theory]
    [InlineData("https://example.com")]
    [InlineData("http://localhost:8080/path")]
    public void ValidateWebUrl_AcceptsHttpAndHttps(string url)
    {
        Assert.True(PathSafety.ValidateWebUrl(url).IsSuccess);
    }

    [Theory]
    [InlineData("file:///C:/Windows/System32/cmd.exe")]
    [InlineData("javascript:alert(1)")]
    [InlineData("ftp://example.com")]
    [InlineData("data:text/html,<script>")]
    [InlineData("not a url")]
    [InlineData("")]
    public void ValidateWebUrl_RejectsEverythingElse(string url)
    {
        Assert.False(PathSafety.ValidateWebUrl(url).IsSuccess);
    }

    [Fact]
    public void IsSafeSearchQuery_RejectsControlCharacters()
    {
        Assert.False(PathSafety.IsSafeSearchQuery("bad\u0001query"));
        Assert.True(PathSafety.IsSafeSearchQuery("VS Code"));
        Assert.True(PathSafety.IsSafeSearchQuery(null));
    }

    [Fact]
    public void NormalizeIdentity_IsCaseInsensitiveAndSeparatorStable()
    {
        string first = PathSafety.NormalizeIdentity(@"C:\Program Files\App");
        string second = PathSafety.NormalizeIdentity(@"C:\Program Files\App\");

        Assert.Equal(first, second);
        Assert.Equal(first, PathSafety.NormalizeIdentity(@"c:\program files\app"));
    }
}
