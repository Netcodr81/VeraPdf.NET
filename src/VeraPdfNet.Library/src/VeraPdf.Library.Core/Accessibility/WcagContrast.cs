namespace VeraPdf.Library.Accessibility;

/// <summary>An sRGB color whose components are normalized to the inclusive range [0, 1].</summary>
public readonly record struct WcagRgbColor(double Red, double Green, double Blue);

/// <summary>WCAG contrast calculations for explicitly supplied sRGB colors.</summary>
public static class WcagContrast
{
    /// <summary>Calculates WCAG relative luminance from normalized sRGB components.</summary>
    public static double RelativeLuminance(WcagRgbColor color)
    {
        Validate(color.Red, nameof(color.Red));
        Validate(color.Green, nameof(color.Green));
        Validate(color.Blue, nameof(color.Blue));

        var red = Linearize(color.Red);
        var green = Linearize(color.Green);
        var blue = Linearize(color.Blue);
        return (0.2126 * red) + (0.7152 * green) + (0.0722 * blue);
    }

    /// <summary>Calculates the WCAG contrast ratio between two sRGB colors.</summary>
    public static double ContrastRatio(WcagRgbColor first, WcagRgbColor second)
    {
        var firstLuminance = RelativeLuminance(first);
        var secondLuminance = RelativeLuminance(second);
        var lighter = Math.Max(firstLuminance, secondLuminance);
        var darker = Math.Min(firstLuminance, secondLuminance);
        return (lighter + 0.05) / (darker + 0.05);
    }

    /// <summary>Tests text contrast; the caller determines whether the text qualifies as large.</summary>
    public static bool MeetsTextContrast(WcagRgbColor foreground, WcagRgbColor background,
        bool largeText = false) =>
        ContrastRatio(foreground, background) >= MinimumTextContrastRatio(largeText);

    /// <summary>Returns 4.5:1 for normal text or 3:1 for large text.</summary>
    public static double MinimumTextContrastRatio(bool largeText = false) => largeText ? 3.0 : 4.5;

    private static double Linearize(double component) => component <= 0.04045
        ? component / 12.92
        : Math.Pow((component + 0.055) / 1.055, 2.4);

    private static void Validate(double component, string parameterName)
    {
        if (!double.IsFinite(component) || component is < 0 or > 1)
            throw new ArgumentOutOfRangeException(parameterName, component,
                "sRGB components must be finite values between 0 and 1.");
    }
}