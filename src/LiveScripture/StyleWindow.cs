using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;

namespace LiveScripture;

/// <summary>
/// "Screen look": background picture, fonts, colours, outline, reference — with a live preview that is
/// drawn by the same code as the projector. Every change applies at once (and to the screen if a verse is up).
/// </summary>
public sealed class StyleWindow : Window
{
    readonly Settings _s;
    readonly Func<(string Ref, IReadOnlyList<(int, string)> Verses)> _sample;
    readonly Action _changed;
    readonly SlideView _preview = new();
    readonly TextBlock _fitNote = new() { Foreground = Ui.B("Warn"), Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };
    StackPanel _form = new();
    readonly ScrollViewer _scroll;

    static Style Look(string name) => (Style)Application.Current.FindResource(name);

    static StackPanel IconText(string glyph, string text)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        p.Children.Add(new TextBlock { Text = glyph, Style = Look("Ico") });
        p.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        return p;
    }
    bool _building;

    static Brush Muted => Ui.B("Muted");
    static readonly string[] Swatches = { "#FFFFFF", "#000000", "#FFC107", "#FFEB3B", "#8FD3FF", "#1E88E5", "#E53935", "#66BB6A", "#B0BEC5", "#101522", "#7E57C2", "#FF8A65" };

    public StyleWindow(Window owner, Settings s, Size screen, Func<(string, IReadOnlyList<(int, string)>)> sample, Action changed)
    {
        _s = s; _sample = sample; _changed = changed;
        Owner = owner;
        Title = "Screen look";
        Width = Math.Min(1320, SystemParameters.WorkArea.Width); Height = Math.Min(800, SystemParameters.WorkArea.Height); MinWidth = 900; MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Ui.B("Window");
        Foreground = Ui.B("Text");
        FontFamily = (FontFamily)Application.Current.Resources["F.Text"]; FontSize = 14;
        _preview.SetAspect(screen.Width, screen.Height);

        UseLayoutRounding = true;
        // The same build as the main window: the picture on the left, the settings in a flush pane on the right.
        var root = new Grid();
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(460) });

        var left = new StackPanel { Margin = new Thickness(20, 0, 20, 20) };
        left.Children.Add(new Border { Height = 48, Child = new TextBlock { Text = "Preview", Style = Look("Head"), ToolTip = "Exactly what the screen will show" } });
        left.Children.Add(new Border
        {
            BorderBrush = Ui.B("LineStrong"), BorderThickness = new Thickness(1), Background = Ui.B("Slide"), ClipToBounds = true,
            Child = new Viewbox { Stretch = Stretch.Uniform, Child = _preview },
        });
        left.Children.Add(_fitNote);
        left.Children.Add(new TextBlock
        {
            Foreground = Muted, Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap, FontSize = 13, LineHeight = 20,
            Text = "This is exactly what the screen will show. Words wrap by themselves and grow as big as fits: one short verse comes out large, a long passage smaller. " +
                   "“Biggest text size” sets how big a short verse may get. Changes are saved and used straight away.",
        });
        root.Children.Add(left);

        var reset = new Button { Content = IconText("\uE7A7", "Reset to the standard look"), Style = Look("Ghost"), HorizontalAlignment = HorizontalAlignment.Left };
        reset.Click += (_, _) =>
        {
            if (MessageBox.Show(this, "Go back to the standard look? Your picture and colours will be cleared.", "Screen look", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            _s.Style = new SlideStyle(); _s.LowerThird = false; BuildForm(); Apply();
        };
        var done = new Button { Content = "Done", Style = Look("Primary"), Padding = new Thickness(22, 0, 22, 0), IsDefault = true, IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right };
        done.Click += (_, _) => Close();
        var foot = new Grid { Margin = new Thickness(12, 10, 20, 10) };
        foot.Children.Add(reset); foot.Children.Add(done);
        var footLine = new Border { BorderBrush = Ui.B("Line"), BorderThickness = new Thickness(0, 1, 0, 0), Child = foot };
        DockPanel.SetDock(footLine, Dock.Bottom);
        _scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _form };
        var pane = new DockPanel();
        pane.Children.Add(footLine); pane.Children.Add(_scroll);
        var right = new Border { Background = Ui.B("Card"), BorderBrush = Ui.B("Line"), BorderThickness = new Thickness(1, 0, 0, 0), Child = pane };
        Grid.SetColumn(right, 1);
        root.Children.Add(right);

        Content = root;
        HookPreviewMouse();
        BuildForm();
        Apply();
        Closed += (_, _) => { if (SaveOnClose) _s.Save(); };
    }

    /// <summary>False in test mode, so taking test pictures never changes the real settings.</summary>
    public bool SaveOnClose { get; set; } = true;

    SlideStyle St => _s.Style;

    void Apply()
    {
        if (_building) return;
        var (r, v) = _sample();
        _preview.Show(St, _s.LowerThird, r, v);
        _preview.UpdateLayout();
        _fitNote.Text = _preview.TooLong ? "This passage is too long to fit at a readable size — on the day, show fewer verses at a time." : "";
        _changed();
    }

    // ---------- move and zoom the picture with the mouse ----------

    Point? _dragFrom;

    void HookPreviewMouse()
    {
        _preview.Cursor = System.Windows.Input.Cursors.SizeAll;
        _preview.Background ??= Brushes.Transparent;
        _preview.MouseLeftButtonDown += (_, e) =>
        {
            if (St.BackgroundImage == null || _s.LowerThird) return;
            _dragFrom = e.GetPosition(_preview);   // in slide units (the preview is scaled down)
            _preview.CaptureMouse();
        };
        _preview.MouseMove += (_, e) =>
        {
            if (_dragFrom is not { } from) return;
            var now = e.GetPosition(_preview);
            var over = _preview.PictureOverflow;
            // Dragging the picture right shows more of its left side.
            if (over.Width > 0) St.BgFocusX = Math.Clamp(St.BgFocusX - (now.X - from.X) / over.Width, 0, 1);
            if (over.Height > 0) St.BgFocusY = Math.Clamp(St.BgFocusY - (now.Y - from.Y) / over.Height, 0, 1);
            _dragFrom = now;
            Apply();
        };
        _preview.MouseLeftButtonUp += (_, _) =>
        {
            if (_dragFrom == null) return;
            _dragFrom = null;
            _preview.ReleaseMouseCapture();
            BuildForm();   // sliders catch up with where the picture was dragged
        };
        _preview.MouseWheel += (_, e) =>
        {
            if (St.BackgroundImage == null || _s.LowerThird) return;
            St.BgZoom = Math.Clamp(St.BgZoom * Math.Pow(1.1, e.Delta / 120.0), 1, 4);
            Apply();
            BuildForm();
            e.Handled = true;
        };
    }

    // ---------- form ----------

    void BuildForm()
    {
        _building = true;
        _form = new StackPanel { Margin = new Thickness(20, 0, 10, 24) };
        var sv = _scroll;
        double keep = sv.VerticalOffset;   // stay where the operator had scrolled to
        sv.Content = _form;
        Dispatcher.BeginInvoke(() => sv.ScrollToVerticalOffset(keep), System.Windows.Threading.DispatcherPriority.Loaded);

        Section("\uE80A", "Layout");
        Row("Where the verse goes", Choice(new[] { ("Full screen", "full"), ("Lower third (band at the bottom)", "lower") }, _s.LowerThird ? "lower" : "full", v => _s.LowerThird = v == "lower"));
        Row("Space around the edges", Slider(40, 260, St.EdgeSpace, v => St.EdgeSpace = v));
        Row("Band colour (lower third)", ColorPick(St.BandColor, v => St.BandColor = v));

        Section("\uEB9F", "Background (full screen)");
        var pick = new Button { Content = IconText("\uE838", "Choose picture…"), Style = Look("Quiet"), Margin = new Thickness(0, 0, 8, 0) };
        pick.Click += (_, _) => ChoosePicture();
        var none = new Button { Content = "No picture", Style = Look("Ghost") };
        none.Click += (_, _) => { St.BackgroundImage = null; BuildForm(); Apply(); };
        var pics = new StackPanel { Orientation = Orientation.Horizontal };
        pics.Children.Add(pick); pics.Children.Add(none);
        Row(St.BackgroundImage == null ? "Picture: none" : "Picture: " + Path.GetFileName(St.BackgroundImage), pics);
        Row("Fit the picture", Choice(new[] { ("Fill the screen (trims edges)", "Fill"), ("Show the whole picture", "Fit"), ("Stretch to the screen", "Stretch") }, St.BackgroundFit, v => St.BackgroundFit = v));
        Row("Zoom in on the picture", Slider(1, 4, St.BgZoom, v => St.BgZoom = v, v => $"{v * 100:0}%"));
        Row("Move left / right", Slider(0, 1, St.BgFocusX, v => St.BgFocusX = v, v => v < 0.03 ? "left" : v > 0.97 ? "right" : $"{v * 100:0}%"));
        Row("Move up / down", Slider(0, 1, St.BgFocusY, v => St.BgFocusY = v, v => v < 0.03 ? "top" : v > 0.97 ? "bottom" : $"{v * 100:0}%"));
        var recentre = new Button { Content = "Re-centre the picture", Style = Look("Quiet") };
        recentre.Click += (_, _) => { St.BgZoom = 1; St.BgFocusX = 0.5; St.BgFocusY = 0.5; BuildForm(); Apply(); };
        Row("", recentre);
        Note("Or drag the picture in the preview to move it, and scroll the mouse wheel over it to zoom.");
        Row("Darken the picture", Slider(0, 0.8, St.Darken, v => St.Darken = v));
        Row("Colour (when no picture)", ColorPick(St.BackgroundColor, v => St.BackgroundColor = v));

        Section("\uE8D2", "Verse text");
        Row("Font", FontPick(St.FontFamily, v => St.FontFamily = v));
        Row("Bold", Check(St.Bold, v => St.Bold = v));
        Row("Colour", ColorPick(St.TextColor, v => St.TextColor = v));
        Row("Biggest text size", Slider(50, 180, St.MaxSize, v => St.MaxSize = v));
        Row("Line spacing", Slider(0.9, 1.6, St.LineSpacing, v => St.LineSpacing = v));
        Row("Line up", Choice(new[] { ("Centre", "Center"), ("Left", "Left"), ("Right", "Right") }, St.Align, v => St.Align = v));
        Row("Outline thickness", Slider(0, 14, St.Outline, v => St.Outline = v));
        Row("Outline colour", ColorPick(St.OutlineColor, v => St.OutlineColor = v));
        Row("Shadow behind the words", Check(St.Shadow, v => { St.Shadow = v; BuildForm(); }));
        if (St.Shadow)
        {
            Row("Shadow distance", Slider(0, 40, St.ShadowDepth, v => St.ShadowDepth = v, v => $"{v:0} px"));
            Row("Shadow angle", Slider(0, 359, St.ShadowAngle, v => St.ShadowAngle = v, v => $"{v:0}° {Direction(v)}"));
            Row("Shadow softness", Slider(0, 40, St.ShadowBlur, v => St.ShadowBlur = v, v => $"{v:0}"));
            Row("Shadow darkness", Slider(0.1, 1, St.ShadowOpacity, v => St.ShadowOpacity = v, v => $"{v * 100:0}%"));
        }

        Section("\uE8FD", "Verse numbers");
        Row("Show verse numbers", Check(St.VerseNumbers, v => { St.VerseNumbers = v; BuildForm(); }));
        if (St.VerseNumbers)
        {
            Row("Position", Choice(new[] { ("Raised", "Raised"), ("On the line", "Line") }, St.NumberRaised ? "Raised" : "Line", v => St.NumberRaised = v == "Raised"));
            Row("Same font as the reference", Check(St.NumberFontFamily == null, v => { St.NumberFontFamily = v ? null : St.RefFontFamily; St.NumberBold = St.RefBold; BuildForm(); }));
            if (St.NumberFontFamily != null)
            {
                Row("Font", FontPick(St.NumberFontFamily, v => St.NumberFontFamily = v));
                Row("Bold", Check(St.NumberBold, v => St.NumberBold = v));
            }
            Row("Same size as the reference", Check(St.NumberSize <= 0, v => { St.NumberSize = v ? 0 : St.RefSize; BuildForm(); }));
            if (St.NumberSize > 0) Row("Size", Slider(20, 130, St.NumberSize, v => St.NumberSize = v));
            Row("Same colour as the reference", Check(St.NumberColor == null, v => { St.NumberColor = v ? null : St.TextColor; BuildForm(); }));
            if (St.NumberColor != null) Row("Colour", ColorPick(St.NumberColor, v => St.NumberColor = v));
        }

        Section("\uE736", "Reference, such as Isaiah 53:5 (NKJV)");
        Row("Font", FontPick(St.RefFontFamily, v => St.RefFontFamily = v));
        Row("Bold", Check(St.RefBold, v => St.RefBold = v));
        Row("Colour", ColorPick(St.RefColor, v => St.RefColor = v));
        Row("Size", Slider(30, 130, St.RefSize, v => St.RefSize = v));
        Row("Position", Choice(new[] { ("Below the verse", "Below"), ("Above the verse", "Above") }, St.RefPosition, v => St.RefPosition = v));
        Row("Show the version (NKJV, NIV…)", Check(St.ShowVersion, v => St.ShowVersion = v));
        _building = false;
    }

    /// <summary>For the test pictures: scroll the settings to a place.</summary>
    internal void ScrollFormTo(double y) { _scroll.UpdateLayout(); _scroll.ScrollToVerticalOffset(y); }

    static string Direction(double deg)
    {
        string[] arrows = { "→", "↗", "↑", "↖", "←", "↙", "↓", "↘" };   // which way the shadow falls
        return arrows[(int)Math.Round(((deg % 360) + 360) % 360 / 45) % 8];
    }

    void ChoosePicture()
    {
        var dlg = new OpenFileDialog { Title = "Choose a background picture", Filter = "Pictures|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff|All files|*.*" };
        // Start in the folder the church's backgrounds are usually in, so the same pictures are easy to reuse.
        foreach (var d in new[] { @"C:\Users\Public\Documents\Softouch\EasyWorship\Default\Resources\Images", @"C:\Users\Public\Documents\Softouch\EasyWorship\Default\Resources\SharedMedia" })
            if (Directory.Exists(d)) { dlg.InitialDirectory = d; break; }
        if (dlg.ShowDialog(this) != true) return;
        if (SlideView.LoadPicture(dlg.FileName) == null) { MessageBox.Show(this, "That file couldn't be opened as a picture.", "Screen look"); return; }
        St.BackgroundImage = dlg.FileName;
        BuildForm(); Apply();
    }

    const double ControlWidth = 232;

    void Section(string glyph, string title)
    {
        if (_form.Children.Count > 0) _form.Children.Add(new Border { Height = 1, Background = Ui.B("Line"), Margin = new Thickness(-20, 14, -10, 0) });
        var p = IconText(glyph, title);
        p.Margin = new Thickness(0, 16, 0, 10);
        ((TextBlock)p.Children[0]).Foreground = Muted;
        ((TextBlock)p.Children[1]).Style = Look("Head");
        _form.Children.Add(p);
    }

    void Note(string text) => _form.Children.Add(new TextBlock { Text = text, Style = Look("Small"), Margin = new Thickness(0, 2, 0, 10) });

    /// <summary>What it is on the left, its control in the same column on the right. Colours get a line of their own below.</summary>
    void Row(string label, FrameworkElement control)
    {
        var g = new Grid { MinHeight = 32, Margin = new Thickness(0, 0, 0, 8) };
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var t = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap, Foreground = Ui.B("Soft"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        g.Children.Add(t);
        System.Windows.Automation.AutomationProperties.SetName(control, label);
        if (control is StackPanel { Tag: TextBox hex } colours)
        {
            colours.Children.Remove(hex);
            hex.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(hex, 1); g.Children.Add(hex);
            _form.Children.Add(g);
            g.Margin = new Thickness(0, 0, 0, 4);
            colours.Margin = new Thickness(-3, 0, 0, 10);
            _form.Children.Add(colours);
            return;
        }
        if (control is CheckBox c)   // the words switch it too
        {
            t.Cursor = System.Windows.Input.Cursors.Hand;
            t.MouseLeftButtonUp += (_, _) => { c.IsChecked = c.IsChecked != true; c.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); };
        }
        control.HorizontalAlignment = HorizontalAlignment.Right;
        control.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(control, 1);
        g.Children.Add(control);
        _form.Children.Add(g);
    }

    FrameworkElement Slider(double min, double max, double value, Action<double> set, Func<double, string>? format = null)
    {
        var sl = new Slider { Minimum = min, Maximum = max, Value = Math.Clamp(value, min, max), Width = ControlWidth - 48, VerticalAlignment = VerticalAlignment.Center };
        var lbl = new TextBlock { Width = 48, TextAlignment = TextAlignment.Right, FontSize = 13, Foreground = Muted, VerticalAlignment = VerticalAlignment.Center };
        string Fmt(double v) => format != null ? format(v) : max <= 2 ? v.ToString("0.00") : v.ToString("0");
        lbl.Text = Fmt(sl.Value);
        sl.ValueChanged += (_, e) => { lbl.Text = Fmt(e.NewValue); set(e.NewValue); Apply(); };
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        p.Children.Add(sl); p.Children.Add(lbl);
        return p;
    }

    FrameworkElement Check(bool value, Action<bool> set)
    {
        var c = new CheckBox { Style = Look("Switch"), IsChecked = value, Margin = new Thickness(0, 0, -8, 0) };   // the style keeps 8 for words beside it
        c.Click += (_, _) => { set(c.IsChecked == true); Apply(); };
        return c;
    }

    FrameworkElement Choice((string Label, string Value)[] options, string current, Action<string> set)
    {
        var cb = new ComboBox { Width = ControlWidth };
        foreach (var o in options) cb.Items.Add(new ComboBoxItem { Content = o.Label, Tag = o.Value });
        cb.SelectedIndex = Math.Max(0, Array.FindIndex(options, o => o.Value == current));
        cb.SelectionChanged += (_, _) => { if (cb.SelectedItem is ComboBoxItem i) { set((string)i.Tag); Apply(); } };
        return cb;
    }

    static List<string>? _fonts;

    FrameworkElement FontPick(string current, Action<string> set)
    {
        _fonts ??= Fonts.SystemFontFamilies.Select(f => f.Source).Distinct().OrderBy(f => f).ToList();
        var cb = new ComboBox { Width = ControlWidth, IsTextSearchEnabled = true, ItemsSource = _fonts, SelectedItem = _fonts.Contains(current) ? current : null };
        cb.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(VirtualizingStackPanel)));
        cb.SelectionChanged += (_, _) => { if (cb.SelectedItem is string f) { set(f); Apply(); } };
        return cb;
    }

    FrameworkElement ColorPick(string current, Action<string> set)
    {
        var hex = new TextBox { Text = current, Width = 104, FontSize = 13, ToolTip = "Any colour as #RRGGBB" };
        var p = new StackPanel { Orientation = Orientation.Horizontal, Tag = hex };   // Row puts the code beside the label
        foreach (var sw in Swatches)
        {
            var b = new Button
            {
                Style = Look("Swatch"), ToolTip = sw, Margin = new Thickness(0, 0, 4, 0),
                Background = SlideStyle.Brush(sw, Colors.Black),
                Tag = string.Equals(sw, current, StringComparison.OrdinalIgnoreCase) ? "selected" : null,
            };
            b.Click += (_, _) =>
            {
                hex.Text = sw;
                foreach (var other in p.Children.OfType<Button>()) other.Tag = other == b ? "selected" : null;
            };
            p.Children.Add(b);
        }
        hex.TextChanged += (_, _) =>
        {
            var t = hex.Text.Trim();
            if (t.StartsWith('#') && (t.Length == 7 || t.Length == 9) && SlideStyle.ToColor(t, Colors.Transparent) is var c && c != Colors.Transparent)
            { set(t); Apply(); }
        };
        p.Children.Add(hex);
        return p;
    }
}
