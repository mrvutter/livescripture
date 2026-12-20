using System.Windows.Media;

namespace LiveScripture;

/// <summary>How a verse looks on the projector. Saved with the settings; edited in the Screen Look window.</summary>
public sealed class SlideStyle
{
    // Background
    public string? BackgroundImage { get; set; } = StandardBackground;
    /// <summary>The picture that comes with the app (our own, deep blue light). New installs and "Reset" start with it.</summary>
    public static string? StandardBackground
    {
        get { var p = System.IO.Path.Combine(AppContext.BaseDirectory, "Backgrounds", "Deep blue.jpg"); return System.IO.File.Exists(p) ? p : null; }
    }
    /// <summary>Fill = zoom to cover the whole screen (edges may be cut); Fit = show the whole picture; Stretch = squash to the screen.</summary>
    public string BackgroundFit { get; set; } = "Fill";
    public string BackgroundColor { get; set; } = "#000000";
    /// <summary>0..0.8: darkens the picture so the words stand out.</summary>
    public double Darken { get; set; } = 0.2;
    /// <summary>1 = as fitted; 2 = twice as big (zoomed in on part of the picture). Up to 4.</summary>
    public double BgZoom { get; set; } = 1;
    /// <summary>Which part of the picture is shown when it is bigger than the screen: 0 = left/top edge, 0.5 = middle, 1 = right/bottom edge.</summary>
    public double BgFocusX { get; set; } = 0.5;
    public double BgFocusY { get; set; } = 0.5;

    // Verse text
    public string FontFamily { get; set; } = "Tahoma";
    public bool Bold { get; set; } = true;
    public string TextColor { get; set; } = "#FFFFFF";
    /// <summary>The biggest the verse may be. Short verses grow to this; long passages shrink to fit.</summary>
    public double MaxSize { get; set; } = 150;
    public string Align { get; set; } = "Center";
    public double LineSpacing { get; set; } = 1.12;
    public bool VerseNumbers { get; set; } = true;
    /// <summary>Colour of the small verse numbers; null = the same colour as the reference.</summary>
    public string? NumberColor { get; set; }
    public double Outline { get; set; } = 5;
    public string OutlineColor { get; set; } = "#000000";
    public bool Shadow { get; set; } = true;
    /// <summary>How far the shadow falls from the letters, in screen pixels.</summary>
    public double ShadowDepth { get; set; } = 5;
    /// <summary>Which way the shadow falls, in degrees: 0 = right, 90 = up, 180 = left, 270 = down, 315 = down-right.</summary>
    public double ShadowAngle { get; set; } = 315;
    /// <summary>How soft the shadow's edge is: 0 = sharp.</summary>
    public double ShadowBlur { get; set; } = 14;
    /// <summary>0..1: how dark the shadow is.</summary>
    public double ShadowOpacity { get; set; } = 0.85;

    // Verse numbers. Left empty, each follows the reference, so the number and the reference look alike.
    /// <summary>Font of the verse numbers; null = the reference's font (and its boldness).</summary>
    public string? NumberFontFamily { get; set; }
    public bool NumberBold { get; set; } = true;
    /// <summary>Size of the verse numbers; 0 = the reference's size. Never bigger than the verse words.</summary>
    public double NumberSize { get; set; }
    /// <summary>True = raised to the top of the letters; false = sitting on the line like the words.</summary>
    public bool NumberRaised { get; set; } = true;

    // Reference ("Isaiah 53:5 (NKJV)")
    public string RefFontFamily { get; set; } = "Tahoma";
    public bool RefBold { get; set; } = true;
    public string RefColor { get; set; } = "#FFC107";
    public double RefSize { get; set; } = 72;
    /// <summary>Below or Above the verse.</summary>
    public string RefPosition { get; set; } = "Below";
    public bool ShowVersion { get; set; } = true;

    // Layout
    public double EdgeSpace { get; set; } = 110;
    public string BandColor { get; set; } = "#E6101522";

    public SlideStyle Clone() => (SlideStyle)MemberwiseClone();

    public static Color ToColor(string? s, Color fallback)
    {
        try { return s == null ? fallback : (Color)ColorConverter.ConvertFromString(s); }
        catch { return fallback; }
    }

    public static SolidColorBrush Brush(string? s, Color fallback)
    {
        var b = new SolidColorBrush(ToColor(s, fallback));
        b.Freeze();
        return b;
    }
}
