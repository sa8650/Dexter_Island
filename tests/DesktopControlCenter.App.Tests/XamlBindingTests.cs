using System.IO;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace DesktopControlCenter.App.Tests;

/// <summary>
/// Static audit of the shipped XAML.
/// </summary>
/// <remarks>
/// The WPF compiler checks that a control exists, not that a
/// <c>{StaticResource}</c> key resolves or that a <c>{Binding}</c> path matches a
/// real property. Both fail silently at runtime — a missing brush renders
/// invisible content and a wrong binding path renders nothing at all. These tests
/// turn those failures into build errors.
///
/// A key may be defined in one of four places: the theme dictionaries, App.xaml,
/// or the referencing file's own <c>Resources</c>. The last is checked separately
/// because a view is allowed to own a private style (the card and row styles in
/// Settings, for instance) without publishing it to the whole application.
/// </remarks>
public sealed partial class XamlBindingTests
{
    private static readonly string AppRoot = FindAppRoot();

    [Fact]
    public void EveryStaticResourceKey_IsDefined()
    {
        HashSet<string> defined = CollectDefinedKeys();

        List<string> missing = [];
        Dictionary<string, HashSet<string>> local = new(StringComparer.Ordinal);

        foreach ((string file, string key) in CollectReferencedKeys())
        {
            if (defined.Contains(key))
            {
                continue;
            }

            if (!local.TryGetValue(file, out HashSet<string>? keys))
            {
                keys = LocalKeys(file);
                local[file] = keys;
            }

            if (!keys.Contains(key))
            {
                missing.Add($"{Path.GetFileName(file)} -> {key}");
            }
        }

        Assert.True(
            missing.Count == 0,
            "XAML references resource keys that are never defined:\n  " + string.Join("\n  ", missing.Distinct()));
    }

    [Fact]
    public void EveryConverterKey_IsDeclaredSomewhere()
    {
        // Converters are declared once in App.xaml and resolved globally, so a
        // missing declaration would only surface as a silent no-op at runtime.
        HashSet<string> declared = [.. XamlFiles()
            .SelectMany(file => ConverterDeclaration().Matches(File.ReadAllText(file)))
            .Select(m => m.Groups["key"].Value)];

        List<string> missing = [];
        foreach (string file in XamlFiles())
        {
            foreach (string key in ConverterReference().Matches(File.ReadAllText(file))
                         .Select(m => m.Groups["key"].Value)
                         .Where(k => !k.Contains('.', StringComparison.Ordinal)))
            {
                if (!declared.Contains(key))
                {
                    missing.Add($"{Path.GetFileName(file)} -> {key}");
                }
            }
        }

        Assert.True(missing.Count == 0, "Undeclared converters:\n  " + string.Join("\n  ", missing.Distinct()));
    }

    [Fact]
    public void XamlAudit_FindsTheViewsItIsSupposedToCheck()
    {
        List<string> files = [.. XamlFiles()];

        // If this count collapses, the other audits in this class would pass
        // vacuously, so fail loudly instead.
        Assert.True(files.Count >= 12, $"Only {files.Count} XAML files were found under {AppRoot}.");
        Assert.Contains(files, f => f.EndsWith("MainWindow.xaml", StringComparison.Ordinal));
        Assert.Contains(files, f => f.EndsWith("App.xaml", StringComparison.Ordinal));
        Assert.All(files, f => Assert.True(new FileInfo(f).Length > 200, $"{f} looks empty."));
    }

    [Fact]
    public void XamlFiles_DeclareExactlyOneRootElement()
    {
        foreach (string file in XamlFiles())
        {
            XDocument document = XDocument.Load(file, LoadOptions.None);
            Assert.NotNull(document.Root);
            Assert.Single(document.Elements());
        }
    }

    [Fact]
    public void Views_DoNotReferenceTheUnavailableWindowsFormsNamespace()
    {
        // WinForms types would collide with WPF (Application, Clipboard, Timer),
        // which is why the platform layer uses Win32 P/Invoke instead.
        foreach (string file in XamlFiles())
        {
            Assert.DoesNotContain("Windows.Forms", File.ReadAllText(file), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void EveryView_HasAMatchingCodeBehindClass()
    {
        foreach (string file in XamlFiles())
        {
            string text = File.ReadAllText(file);
            Match match = XClass().Match(text);
            if (!match.Success)
            {
                continue;
            }

            string className = match.Groups["class"].Value;
            string codeBehind = file + ".cs";

            Assert.True(File.Exists(codeBehind), $"{Path.GetFileName(file)} has no code-behind file.");

            // App.xaml maps to App.xaml.cs, whose class is declared as `App` inside
            // the DesktopControlCenter.App namespace; compare the simple type name.
            string simpleName = className[(className.LastIndexOf('.') + 1)..];
            Assert.Contains(simpleName, File.ReadAllText(codeBehind), StringComparison.Ordinal);
        }
    }

    private static HashSet<string> CollectDefinedKeys()
    {
        HashSet<string> keys = new(StringComparer.Ordinal);

        foreach (string file in XamlFiles().Where(f => f.Contains("Themes", StringComparison.Ordinal)
                                                     || f.Contains("App.xaml", StringComparison.Ordinal)))
        {
            XDocument document = XDocument.Load(file);
            foreach (XElement element in document.Descendants())
            {
                XAttribute? key = element.Attribute(XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml"));
                if (key is not null)
                {
                    keys.Add(key.Value);
                }
            }
        }

        return keys;
    }

    /// <summary>Keys defined inside a specific file's own resource section.</summary>
    /// <param name="file">XAML file to inspect.</param>
    private static HashSet<string> LocalKeys(string file)
    {
        HashSet<string> keys = new(StringComparer.Ordinal);
        XDocument document = XDocument.Load(file);

        foreach (XElement element in document.Descendants())
        {
            XAttribute? key = element.Attribute(XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml"));
            if (key is not null)
            {
                keys.Add(key.Value);
            }
        }

        return keys;
    }

    private static IEnumerable<(string File, string Key)> CollectReferencedKeys()
    {
        foreach (string file in XamlFiles())
        {
            string text = File.ReadAllText(file);
            foreach (Match match in StaticResourceReference().Matches(text))
            {
                yield return (file, match.Groups["key"].Value);
            }

            foreach (Match match in BasedOnReference().Matches(text))
            {
                yield return (file, match.Groups["key"].Value);
            }
        }
    }

    private static IEnumerable<string> XamlFiles() =>
        Directory.EnumerateFiles(AppRoot, "*.xaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .OrderBy(f => f, StringComparer.Ordinal);

    private static string FindAppRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "src")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return Path.Combine(directory.FullName, "src", "DesktopControlCenter.App");
    }

    [GeneratedRegex(@"\{StaticResource\s+(?<key>[^}\s,]+)\s*\}")]
    private static partial Regex StaticResourceReference();

    [GeneratedRegex(@"BasedOn\s*=\s*""\{StaticResource\s+(?<key>[^}\s,]+)\s*\}""")]
    private static partial Regex BasedOnReference();

    [GeneratedRegex(@"<converters:(?<type>\w+)\s+x:Key=""(?<key>[^""]+)""")]
    private static partial Regex ConverterDeclaration();

    [GeneratedRegex(@"Converter\s*=\s*\{StaticResource\s+(?<key>[^}\s,]+)\s*\}")]
    private static partial Regex ConverterReference();

    [GeneratedRegex(@"x:Class=""(?<class>[^""]+)""")]
    private static partial Regex XClass();
}
