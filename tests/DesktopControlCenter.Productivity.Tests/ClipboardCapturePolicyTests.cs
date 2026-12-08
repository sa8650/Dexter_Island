using DesktopControlCenter.Core.Models;
using DesktopControlCenter.Productivity.Clipboard;
using Xunit;

namespace DesktopControlCenter.Productivity.Tests;

/// <summary>
/// Capture rules, including the guarantee that collection is off until enabled.
/// </summary>
public sealed class ClipboardCapturePolicyTests
{
    private static ClipboardSettings Enabled(int maxLength = 1000) => new()
    {
        Enabled = true,
        MaxEntryLength = maxLength,
    };

    [Fact]
    public void Evaluate_DisabledByDefault()
    {
        ClipboardCapturePolicy policy = new();

        Assert.Equal(CaptureDecision.CollectionDisabled, policy.Evaluate("hello", new ClipboardSettings()));
    }

    [Fact]
    public void Evaluate_StoresNormalText()
    {
        Assert.Equal(CaptureDecision.Store, new ClipboardCapturePolicy().Evaluate("hello", Enabled()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public void Evaluate_RejectsBlank(string text)
    {
        Assert.Equal(CaptureDecision.Empty, new ClipboardCapturePolicy().Evaluate(text, Enabled()));
    }

    [Fact]
    public void Evaluate_RejectsOversizedText()
    {
        ClipboardCapturePolicy policy = new();

        Assert.Equal(CaptureDecision.TooLong, policy.Evaluate(new string('a', 101), Enabled(maxLength: 100)));
    }

    [Fact]
    public void Evaluate_RejectsConsecutiveDuplicate()
    {
        ClipboardCapturePolicy policy = new();
        ClipboardSettings settings = Enabled();

        Assert.Equal(CaptureDecision.Store, policy.Evaluate("value", settings));
        Assert.Equal(CaptureDecision.Duplicate, policy.Evaluate("value", settings));
    }

    [Fact]
    public void Evaluate_AllowsSameValueAfterReset()
    {
        ClipboardCapturePolicy policy = new();
        ClipboardSettings settings = Enabled();

        policy.Evaluate("value", settings);
        policy.Reset();

        Assert.Equal(CaptureDecision.Store, policy.Evaluate("value", settings));
    }

    [Fact]
    public void Evaluate_RejectsControlCharacterOnlyText()
    {
        ClipboardCapturePolicy policy = new();

        Assert.Equal(CaptureDecision.Unusable, policy.Evaluate("\u0001\u0002", Enabled()));
    }
}
