using DesktopControlCenter.Core.Common;
using Xunit;

namespace DesktopControlCenter.Core.Tests;

/// <summary>Shortcut parsing must be strict enough to protect the hotkey API.</summary>
public sealed class HotkeyGestureTests
{
    [Theory]
    [InlineData("Ctrl+Shift+Space", "Ctrl+Shift+Space")]
    [InlineData("ctrl+shift+space", "Ctrl+Shift+Space")]
    [InlineData("Control+Alt+L", "Ctrl+Alt+L")]
    [InlineData("Win+F5", "Win+F5")]
    [InlineData("Ctrl+Shift+1", "Ctrl+Shift+1")]
    [InlineData("Alt+`", "Alt+`")]
    public void Parse_AcceptsValidGestures(string input, string expectedCanonical)
    {
        OperationResult<HotkeyGesture> result = HotkeyGesture.Parse(input);

        Assert.True(result.IsSuccess, result.Error);
        Assert.Equal(expectedCanonical, result.Value!.ToString());
        Assert.True(result.Value.IsValid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Space")]
    [InlineData("Ctrl")]
    [InlineData("Ctrl+Shift")]
    [InlineData("Ctrl+A+B")]
    [InlineData("Ctrl+Nope")]
    [InlineData("Ctrl+F25")]
    public void Parse_RejectsInvalidGestures(string? input)
    {
        OperationResult<HotkeyGesture> result = HotkeyGesture.Parse(input);

        Assert.False(result.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }

    [Fact]
    public void Parse_MapsSpaceToVirtualKey32()
    {
        HotkeyGesture gesture = HotkeyGesture.Parse("Ctrl+Space").Value!;

        Assert.Equal(0x20u, gesture.VirtualKey);
        Assert.True(gesture.Modifiers.HasFlag(HotkeyModifiers.Control));
    }

    [Fact]
    public void Parse_MapsFunctionKeys()
    {
        Assert.Equal(0x70u, HotkeyGesture.Parse("Ctrl+F1").Value!.VirtualKey);
        Assert.Equal(0x87u, HotkeyGesture.Parse("Ctrl+F24").Value!.VirtualKey);
    }
}
