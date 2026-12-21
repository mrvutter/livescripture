using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace LiveScripture;

/// <summary>
/// Dark or light for the operator's windows (the projected verse keeps its own look).
/// The colours are named brushes that everything refers to live (DynamicResource), so switching swaps them and every
/// control and template follows at once, without a restart.
/// Light follows HeroUI's light theme: white surfaces, zinc lines and text, the same amber for actions.
/// </summary>
public static class AppTheme
{
    public const string Dark = "Dark", Light = "Light", System = "System";

    static readonly (string Key, string Dark, string Light)[] Palette =
    {
        ("Window",     "#141414", "#F7F7F8"),
        ("Card",       "#1A1A1A", "#FFFFFF"),
        ("Field",      "#202020", "#F4F4F5"),
        ("FieldHover", "#262626", "#E4E4E7"),
        ("Raised",     "#2A2A2A", "#E4E4E7"),
        ("Line",       "#252525", "#E4E4E7"),
        ("LineStrong", "#353535", "#D4D4D8"),
        ("Text",       "#EDEDED", "#11181C"),
        ("Soft",       "#C2C2C2", "#3F3F46"),
        ("Muted",      "#9C9C9C", "#71717A"),
        ("Accent",     "#C08532", "#C08532"),
        ("AccentSoft", "#33C08532", "#29C08532"),
        ("AccentText", "#E0AE62", "#94600F"),
        ("OnAccent",   "#FFFFFF", "#FFFFFF"),
        ("Light",      "#EDEDED", "#18181B"),
        ("OnLight",    "#141414", "#FFFFFF"),
        ("Ref",        "#E3B25C", "#9A6412"),
        ("Go",         "#C08532", "#C08532"),
        ("OnGo",       "#141414", "#141414"),
        ("Stop",       "#C4523F", "#C4523F"),
        ("LiveText",   "#E8917E", "#B23A27"),
        ("LiveSoft",   "#2EC4523F", "#1FC4523F"),
        ("Good",       "#3FB58B", "#1F8F66"),
        ("Quote",      "#C2C2C2", "#3F3F46"),
        ("Warn",       "#E0AE62", "#94600F"),
        ("Slide",      "#0E0E0E", "#0E0E0E"),   // the preview of the projector stays dark: it is what the room sees
        ("HoverWash",  "#0FEDEDED", "#0A000000"),
        ("PressWash",  "#22000000", "#14000000"),
        ("Focus",      "#C2C2C2", "#52525B"),     // keyboard focus ring
        ("LightHover", "#D3D2CF", "#27272A"),     // the light/dark main button (Start listening) under the mouse
        ("Thumb",      "#EDEDED", "#3F3F46"),     // slider knob
        ("Scroll",     "#38362F", "#D4D4D8"),     // scroll bar handle, plain and under the mouse and dragged
        ("ScrollHover","#55534C", "#A1A1AA"),
        ("ScrollDrag", "#6B6963", "#71717A"),
        ("KeyChip",    "#14EDEDED", "#0F000000"),  // the small key labels (Ctrl F)
    };

    public static bool IsLight { get; private set; }   // the app starts dark, as Theme.xaml draws it
    public static event Action? Changed;

    /// <summary>True when Windows is set to light for apps (Settings, Personalisation, Colours).</summary>
    public static bool WindowsIsLight()
    {
        try { return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0) is int v && v == 1; }
        catch { return false; }
    }

    static string _mode = Dark;
    static bool _watching;

    public static void Apply(string? mode)
    {
        _mode = mode is Light or System ? mode : Dark;
        bool light = _mode == Light || _mode == System && WindowsIsLight();
        if (_mode == System && !_watching)
        {
            _watching = true;   // Windows changed between light and dark while the app is open
            SystemEvents.UserPreferenceChanged += (_, e) =>
            {
                if (e.Category == UserPreferenceCategory.General && _mode == System)
                    Application.Current?.Dispatcher.BeginInvoke(() => Apply(System));
            };
        }
        if (light != IsLight)
        {
            IsLight = light;
            // New brushes under the same names: every {DynamicResource B.…} and SetResourceReference follows by itself.
            var res = Application.Current.Resources;
            foreach (var (key, dark, lightHex) in Palette)
            {
                var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(light ? lightHex : dark));
                b.Freeze();
                res["B." + key] = b;
            }
            Changed?.Invoke();   // for the few things that are painted by code and cannot hold a reference
        }
        foreach (Window w in Application.Current.Windows) TitleBar(w);
    }

    [global::System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    /// <summary>The title bar matches the window, dark or light (Windows 10 2004+ / 11; ignored elsewhere).</summary>
    public static void TitleBar(Window w)
    {
        try
        {
            var hwnd = new global::System.Windows.Interop.WindowInteropHelper(w).Handle;
            if (hwnd == IntPtr.Zero) return;
            int dark = IsLight ? 0 : 1;
            DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
            int back = IsLight ? 0xF8F7F7 : 0x141414, text = IsLight ? 0x5A5252 : 0x9C9C9C;   // 0xBBGGRR: the window colour, so bar and window read as one
            DwmSetWindowAttribute(hwnd, 35, ref back, sizeof(int));
            DwmSetWindowAttribute(hwnd, 36, ref text, sizeof(int));
        }
        catch { }
    }
}
