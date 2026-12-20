using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace LiveScripture;

/// <summary>
/// Draws one verse slide at a fixed design width of 1920 (height follows the screen's shape).
/// The projector window, the operator's preview and the Screen Look editor all use this, so the
/// previews are exactly what the congregation sees.
/// </summary>
public sealed class SlideView : Grid
{
    public const double DesignWidth = 1920;

    readonly Image _picture = new() { Stretch = Stretch.Fill };
    readonly Canvas _pictureArea = new() { ClipToBounds = true };
    readonly Border _darken = new() { Background = Brushes.Black };
    readonly Border _band = new() { VerticalAlignment = VerticalAlignment.Bottom };
    readonly SlideText _text = new();

    public SlideView()
    {
        Width = DesignWidth;
        Height = 1080;
        ClipToBounds = true;
        _pictureArea.Children.Add(_picture);
        Children.Add(_pictureArea);
        Children.Add(_darken);
        Children.Add(_band);
        Children.Add(_text);
        SnapsToDevicePixels = true;
    }

    /// <summary>True when the passage is too long even at the smallest size (the operator is told to show fewer verses).</summary>
    public bool TooLong => _text.TooLong;

    /// <summary>Match the projector's shape (16:9, 4:3, 16:10...) so nothing is squashed.</summary>
    public void SetAspect(double screenWidth, double screenHeight)
    {
        if (screenWidth > 0 && screenHeight > 0) Height = Math.Round(DesignWidth * screenHeight / screenWidth);
    }

    public void Show(SlideStyle st, bool lowerThird, string reference, IReadOnlyList<(int Num, string Text)> verses)
    {
        if (lowerThird)
        {
            Background = Brushes.Transparent;
            _pictureArea.Visibility = Visibility.Collapsed;
            PictureOverflow = new Size(0, 0);
            _darken.Visibility = Visibility.Collapsed;
            _band.Visibility = Visibility.Visible;
            _band.Background = SlideStyle.Brush(st.BandColor, Color.FromArgb(0xE6, 0x10, 0x15, 0x22));
            _band.Height = Math.Round(Height / 3);
            double m = Math.Min(st.EdgeSpace, 90);
            _text.Area = new Rect(m, Height - _band.Height + 22, DesignWidth - 2 * m, _band.Height - 44);
            _text.TopAligned = true;
        }
        else
        {
            Background = SlideStyle.Brush(st.BackgroundColor, Colors.Black);
            _band.Visibility = Visibility.Collapsed;
            var img = LoadPicture(st.BackgroundImage);
            _picture.Source = img;
            _pictureArea.Visibility = img != null ? Visibility.Visible : Visibility.Collapsed;
            PlacePicture(img, st);
            _darken.Visibility = img != null && st.Darken > 0 ? Visibility.Visible : Visibility.Collapsed;
            _darken.Opacity = Math.Clamp(st.Darken, 0, 0.9);
            double m = st.EdgeSpace;
            _text.Area = new Rect(m, m * 0.75, DesignWidth - 2 * m, Height - 1.5 * m);
            _text.TopAligned = false;
        }
        _text.Look = st;
        _text.Reference = reference;
        _text.Verses = verses;
        _text.Effect = st.Shadow ? new DropShadowEffect { Color = Colors.Black, ShadowDepth = 5, BlurRadius = 14, Opacity = 0.85, Direction = 315 } : null;
        _text.InvalidateVisual();
    }

    public void ShowNothing()
    {
        _text.Verses = Array.Empty<(int, string)>();
        _text.Reference = "";
        _text.InvalidateVisual();
    }

    /// <summary>How far the (zoomed) picture is bigger than the screen; dragging moves within this.</summary>
    public Size PictureOverflow { get; private set; }

    /// <summary>Sizes the picture for its fit mode, zooms it, and moves it so the chosen part is on screen.</summary>
    void PlacePicture(BitmapSource? img, SlideStyle st)
    {
        PictureOverflow = new Size(0, 0);
        if (img == null || img.PixelWidth == 0 || img.PixelHeight == 0) return;
        double W = DesignWidth, H = Height, iw = img.PixelWidth, ih = img.PixelHeight;
        double zoom = Math.Clamp(st.BgZoom, 1, 4);
        double dw, dh;
        switch (st.BackgroundFit)
        {
            case "Stretch": dw = W; dh = H; break;
            case "Fit": { double s = Math.Min(W / iw, H / ih); dw = iw * s; dh = ih * s; break; }
            default: { double s = Math.Max(W / iw, H / ih); dw = iw * s; dh = ih * s; break; }
        }
        dw *= zoom; dh *= zoom;
        _pictureArea.Width = W; _pictureArea.Height = H;
        _picture.Width = dw; _picture.Height = dh;
        // Where the slack goes: focus 0 shows the left/top edge, 1 the right/bottom edge, 0.5 the middle.
        Canvas.SetLeft(_picture, (W - dw) * Math.Clamp(st.BgFocusX, 0, 1));
        Canvas.SetTop(_picture, (H - dh) * Math.Clamp(st.BgFocusY, 0, 1));
        PictureOverflow = new Size(Math.Max(0, dw - W), Math.Max(0, dh - H));
    }

    static readonly Dictionary<string, BitmapSource?> _pictures = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Loads a background picture once and keeps it (decoded at screen size, so big photos stay light).</summary>
    public static BitmapSource? LoadPicture(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        if (_pictures.TryGetValue(path, out var cached)) return cached;
        BitmapSource? bmp = null;
        try
        {
            if (File.Exists(path))
            {
                var b = new BitmapImage();
                b.BeginInit();
                b.UriSource = new Uri(path);
                b.CacheOption = BitmapCacheOption.OnLoad;   // don't keep the file locked
                b.DecodePixelWidth = 2560;
                b.EndInit();
                b.Freeze();
                bmp = b;
            }
        }
        catch { bmp = null; }
        _pictures[path] = bmp;
        return bmp;
    }
}

/// <summary>The words of the slide: wraps the verse, picks the biggest size that fits, and draws an outline around the letters.</summary>
sealed class SlideText : FrameworkElement
{
    public SlideStyle Look = new();
    public string Reference = "";
    public IReadOnlyList<(int Num, string Text)> Verses = Array.Empty<(int, string)>();
    public Rect Area;
    public bool TopAligned;
    public bool TooLong { get; private set; }

    const double MinSize = 30;
    static readonly string Sup = "⁰¹²³⁴⁵⁶⁷⁸⁹";

    static string Superscript(int n) => string.Concat(n.ToString(CultureInfo.InvariantCulture).Select(c => Sup[c - '0']));

    /// <summary>The verse text, plus where each small verse number sits in it (to colour them).</summary>
    public (string Text, List<(int Start, int Length)> Numbers) VerseText()
    {
        var sb = new System.Text.StringBuilder();
        var nums = new List<(int, int)>();
        foreach (var v in Verses)
        {
            if (sb.Length > 0) sb.Append(' ');
            if (Look.VerseNumbers && v.Num > 0)
            {
                var n = Superscript(v.Num);
                nums.Add((sb.Length, n.Length));
                sb.Append(n).Append('\u202F');
            }
            sb.Append(v.Text);
        }
        return (sb.ToString(), nums);
    }

    static TextAlignment Alignment(string a) => a switch { "Left" => TextAlignment.Left, "Right" => TextAlignment.Right, _ => TextAlignment.Center };

    FormattedText Make(string text, string font, bool bold, double size, Brush brush, double lineSpacing)
    {
        var tf = new Typeface(new FontFamily(font), FontStyles.Normal, bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal);
        var ft = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, tf, size, brush, 1.0)
        {
            MaxTextWidth = Math.Max(10, Area.Width),
            TextAlignment = Alignment(Look.Align),
            LineHeight = size * lineSpacing,
        };
        return ft;
    }

    protected override void OnRender(DrawingContext dc)
    {
        TooLong = false;
        if (Verses.Count == 0 || Area.Width <= 0 || Area.Height <= 0) return;
        var st = Look;
        var fill = SlideStyle.Brush(st.TextColor, Colors.White);
        var refFill = SlideStyle.Brush(st.RefColor, Color.FromRgb(0xFF, 0xC1, 0x07));
        var (text, numbers) = VerseText();
        var numFill = SlideStyle.Brush(st.NumberColor ?? st.RefColor, Color.FromRgb(0xFF, 0xC1, 0x07));

        // Reference: its own size, shrunk only if it would take more than a quarter of the height.
        FormattedText? refFt = null;
        if (!string.IsNullOrWhiteSpace(Reference))
        {
            double rs = TopAligned ? Math.Min(st.RefSize, 52) : st.RefSize;
            refFt = Make(Reference, st.RefFontFamily, st.RefBold, rs, refFill, 1.1);
            while (refFt.Height > Area.Height * 0.25 && rs > 20) { rs -= 4; refFt = Make(Reference, st.RefFontFamily, st.RefBold, rs, refFill, 1.1); }
        }
        double gap = refFt == null ? 0 : (TopAligned ? 8 : refFt.Height * 0.35);
        double avail = Area.Height - (refFt?.Height ?? 0) - gap;

        // Biggest verse size that fits: few words come out large, long passages shrink.
        double maxSize = TopAligned ? Math.Min(st.MaxSize, 64) : st.MaxSize;
        double lo = Math.Min(MinSize, maxSize), hi = maxSize;
        FormattedText ft = Make(text, st.FontFamily, st.Bold, hi, fill, st.LineSpacing);
        if (ft.Height > avail)
        {
            for (int i = 0; i < 14; i++)
            {
                double mid = (lo + hi) / 2;
                if (Make(text, st.FontFamily, st.Bold, mid, fill, st.LineSpacing).Height <= avail) lo = mid; else hi = mid;
            }
            ft = Make(text, st.FontFamily, st.Bold, lo, fill, st.LineSpacing);
            if (ft.Height > avail)
            {
                TooLong = true;
                ft.MaxTextHeight = Math.Max(lo * st.LineSpacing, avail);
                ft.Trimming = TextTrimming.WordEllipsis;
            }
        }

        foreach (var (start, len) in numbers) ft.SetForegroundBrush(numFill, start, len);
        double blockH = ft.Height + gap + (refFt?.Height ?? 0);
        double y = TopAligned ? Area.Y : Area.Y + Math.Max(0, (Area.Height - blockH) / 2);
        double outline = TopAligned ? Math.Min(st.Outline, 4) : st.Outline;
        var pen = outline > 0 ? new Pen(SlideStyle.Brush(st.OutlineColor, Colors.Black), outline * 2) { LineJoin = PenLineJoin.Round } : null;

        void Draw(FormattedText f, double top, Brush brush)
        {
            var geo = f.BuildGeometry(new Point(Area.X, top));
            if (pen != null) dc.DrawGeometry(null, pen, geo);   // outline first, letters on top: the edge stays outside
            dc.DrawText(f, new Point(Area.X, top));            // letters keep their own colours (yellow numbers)
        }

        if (refFt != null && st.RefPosition == "Above")
        {
            Draw(refFt, y, refFill);
            Draw(ft, y + refFt.Height + gap, fill);
        }
        else
        {
            Draw(ft, y, fill);
            if (refFt != null) Draw(refFt, y + ft.Height + gap, refFill);
        }
    }
}
