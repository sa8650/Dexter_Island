namespace DesktopControlCenter.Core.Common;

/// <summary>Centralised branding so the product can be renamed in one place.</summary>
public static class Branding
{
    /// <summary>Display name of the product.</summary>
    public const string ProductName = "Desktop Control Center";

    /// <summary>Short name used where space is limited (tray tooltip, pill label).</summary>
    public const string ShortName = "Control Center";

    /// <summary>Vendor name shown in the installer and About view.</summary>
    public const string VendorName = "Dexter Island";

    /// <summary>Two-word marketing tagline.</summary>
    public const string Tagline = "Your desktop, one island.";

    /// <summary>Version reported by the About view and diagnostic exports.</summary>
    public static string Version =>
        typeof(Branding).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
}
