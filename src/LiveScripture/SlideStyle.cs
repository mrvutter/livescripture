using System.Windows.Media;

namespace LiveScripture;

/// <summary>How a verse looks on the projector. Saved with the settings; edited in the Screen Look window.</summary>
public sealed class SlideStyle
{
    // Background
    public string? BackgroundImage { get; set; }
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
