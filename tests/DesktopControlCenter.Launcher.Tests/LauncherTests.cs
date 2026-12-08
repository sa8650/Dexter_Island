using DesktopControlCenter.Core.Common;
using DesktopControlCenter.Core.Interfaces;
using DesktopControlCenter.Core.Models;
using DesktopControlCenter.Launcher.Services;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace DesktopControlCenter.Launcher.Tests;

/// <summary>
/// Search ranking, favourite handling, shortcut validation and launch-request
/// rejection. No test launches a real process or opens a real URL.
/// </summary>
public sealed class LauncherTests
{
    private static LauncherItem Item(string name, string target = @"C:\Apps\app.exe", LauncherItemKind kind = LauncherItemKind.Application) =>
        new()
        {
            Id = ShortcutIndex.BuildId(target + "|" + name),
            Name = name,
            Target = target,
            Kind = kind,
        };

    [Fact]
    public void Score_ExactBeatsPrefixBeatsWord()
    {
        LauncherItem exact = Item("code");
        LauncherItem prefix = Item("code insiders");
        LauncherItem word = Item("Visual code studio");

        Assert.Equal(MatchQuality.Exact, LauncherSearch.Score(exact, "code"));
        Assert.Equal(MatchQuality.Prefix, LauncherSearch.Score(prefix, "code"));
        Assert.Equal(MatchQuality.Word, LauncherSearch.Score(word, "code"));
    }

    [Fact]
    public void Score_ReturnsNoneForUnrelatedQuery()
    {
        Assert.Equal(MatchQuality.None, LauncherSearch.Score(Item("Notepad"), "photoshop"));
    }

    [Fact]
    public void Rank_OrdersByMatchQuality()
    {
        LauncherItem[] items = [Item("Visual Studio Code"), Item("Code"), Item("Shortcut to code")];

        IReadOnlyList<LauncherItem> ranked = LauncherSearch.Rank(items, "code");

        Assert.Equal("Code", ranked[0].Name);
        Assert.Equal(3, ranked.Count);
    }

    [Fact]
    public void Rank_RespectsLimit()
    {
        LauncherItem[] items = Enumerable.Range(0, 30).Select(i => Item($"App {i}")).ToArray();

        Assert.Equal(5, LauncherSearch.Rank(items, "app", limit: 5).Count);
    }

    [Fact]
    public void Rank_BlankQueryShowsFavoritesFirst()
    {
        LauncherItem favourite = Item("Favourite");
        LauncherItem other = Item("Other");
        HashSet<string> favourites = [favourite.Id];

        IReadOnlyList<LauncherItem> ranked = LauncherSearch.Rank([other, favourite], null, favourites);

        Assert.Equal("Favourite", ranked[0].Name);
    }

    [Fact]
    public void Rank_SearchMatchesTargetPath()
    {
        LauncherItem item = Item("Notes", @"C:\Users\me\Documents\notes.txt", LauncherItemKind.File);

        Assert.Equal(MatchQuality.Path, LauncherSearch.Score(item, "Documents"));
    }

    [Fact]
    public void CreateCustomItem_RejectsUnsafeTarget()
    {
        CustomShortcut shortcut = new()
        {
            Name = "Bad",
            Target = "javascript:alert(1)",
            Kind = LauncherItemKind.Website,
        };

        Assert.Null(ShortcutIndex.CreateCustomItem(shortcut));
    }

    [Fact]
    public void CreateCustomItem_AcceptsValidWebShortcut()
    {
        CustomShortcut shortcut = new()
        {
            Name = "Docs",
            Target = "https://example.com/docs",
            Kind = LauncherItemKind.Website,
        };

        LauncherItem? item = ShortcutIndex.CreateCustomItem(shortcut);

        Assert.NotNull(item);
        Assert.Equal(LauncherItemKind.Website, item!.Kind);
    }

    [Fact]
    public async Task LaunchAsync_RejectsMissingTargetWithoutStartingProcess()
    {
        IProcessLauncher launcher = Substitute.For<IProcessLauncher>();
        launcher.Launch(Arg.Any<LauncherItem>())
            .Returns(OperationResult.Fail("The file or folder no longer exists."));

        LauncherService service = CreateService(launcher: launcher);
        LauncherItem item = Item("Gone", @"C:\definitely\missing.exe");

        OperationResult<bool> result = await service.LaunchAsync(item);

        Assert.False(result.IsSuccess);
        launcher.Received(1).Launch(Arg.Any<LauncherItem>());
    }

    [Fact]
    public async Task LaunchAsync_RecordsSuccessfulLaunch()
    {
        IProcessLauncher launcher = Substitute.For<IProcessLauncher>();
        launcher.Launch(Arg.Any<LauncherItem>()).Returns(OperationResult.Ok());

        LauncherService service = CreateService(launcher: launcher);
        LauncherItem item = Item("Notepad");

        OperationResult<bool> result = await service.LaunchAsync(item);

        Assert.True(result.IsSuccess);
        Assert.Contains(service.GetRecents(), r => r.Name == "Notepad");
    }

    [Fact]
    public async Task AddCustomShortcutAsync_RejectsInvalidPath()
    {
        LauncherService service = CreateService();

        OperationResult<LauncherItem> result = await service.AddCustomShortcutAsync(
            "Missing", @"C:\does\not\exist.exe", LauncherItemKind.Application);

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task AddCustomShortcutAsync_RejectsBlankName()
    {
        LauncherService service = CreateService();

        OperationResult<LauncherItem> result = await service.AddCustomShortcutAsync(
            "   ", "https://example.com", LauncherItemKind.Website);

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task AddCustomShortcutAsync_StoresValidWebsite()
    {
        LauncherService service = CreateService();

        OperationResult<LauncherItem> result = await service.AddCustomShortcutAsync(
            "Example", "https://example.com", LauncherItemKind.Website);

        Assert.True(result.IsSuccess, result.Error);
        Assert.Single(service.GetCustomShortcuts());
    }

    [Fact]
    public void Search_RejectsControlCharactersInQuery()
    {
        LauncherService service = CreateService();

        Assert.Empty(service.Search("bad\u0007query"));
    }

    private static LauncherService CreateService(ILauncherRepository? repository = null, IProcessLauncher? launcher = null)
    {
        ILauncherRepository repo = repository ?? Substitute.For<ILauncherRepository>();
        repo.GetFavoritesAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<LauncherItem>>([]));
        repo.GetRecentAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<LauncherItem>>([]));
        repo.GetCustomShortcutsAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<CustomShortcut>>([]));
        repo.AddCustomShortcutAsync(Arg.Any<CustomShortcut>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.Arg<CustomShortcut>()));
        repo.SetFavoriteAsync(Arg.Any<LauncherItem>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        repo.RecordLaunchAsync(Arg.Any<LauncherItem>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        ISettingsService settings = Substitute.For<ISettingsService>();
        settings.Current.Returns(new AppSettings());
        settings.SaveAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(OperationResult.Ok()));

        return new LauncherService(
            new ShortcutIndex(NullLogger<ShortcutIndex>.Instance),
            repo,
            launcher ?? Substitute.For<IProcessLauncher>(),
            settings,
            NullLogger<LauncherService>.Instance);
    }
}
